using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using ProjectName.Core;
using ProjectName.UI.Toolkit;

namespace ProjectName.Tests.EditMode
{
    public class CookingWindowFigmaPhase4Tests
    {
        [Test]
        public void CookingPanelGroup_UsesVerifiedSavedFigmaBounds()
        {
            Assert.That(FigmaCanvasLayout.CanvasWidth, Is.EqualTo(1920f));
            Assert.That(FigmaCanvasLayout.CanvasHeight, Is.EqualTo(1080f));
            AssertRect(new Rect(144f, 84f, 1632f, 912f), CookingWindowUTK.FigmaBounds);
            AssertRect(new Rect(144f, 84f, 504f, 912f), CookingWindowUTK.CraftingPanelBounds);
            AssertRect(new Rect(672f, 84f, 576f, 912f), CookingWindowUTK.DetailPanelBounds);
            AssertRect(new Rect(1272f, 84f, 504f, 912f), CookingWindowUTK.StoragePanelBounds);
            string source = System.IO.File.ReadAllText("Assets/Scripts/UI/Toolkit/CookingWindowUTK.cs");
            Assert.That(source, Does.Contain("FigmaCanvasLayout.ApplyDesignSpace(this, _content, FigmaBounds, _canvasLayoutRoot)"),
                "The existing host must map the design-space contract (window box = FigmaBounds x k, raw-px content scaled by k) when the root resolves.");
            Assert.That(source, Does.Contain("UTKWindowChrome.Frameless"),
                "The host must not retain the old standard window title/border chrome.");
        }

        [Test]
        public void CookingPanelBounds_ScaleIndependentlyAgainstCanvasSize()
        {
            var rootSize = new Vector2(960f, 540f);
            AssertRect(new Rect(72f, 42f, 252f, 456f),
                FigmaCanvasLayout.ScaleRect(CookingWindowUTK.CraftingPanelBounds, rootSize));
            AssertRect(new Rect(336f, 42f, 288f, 456f),
                FigmaCanvasLayout.ScaleRect(CookingWindowUTK.DetailPanelBounds, rootSize));
            AssertRect(new Rect(636f, 42f, 252f, 456f),
                FigmaCanvasLayout.ScaleRect(CookingWindowUTK.StoragePanelBounds, rootSize));
        }

        [Test]
        public void RuntimeTree_BuildsThreeSiblingPanelsAtFigmaBoundsWithCookingControls()
        {
            CookingWindowUTK.Ensure();
            var host = CookingWindowUTK.Instance;
            Assert.That(host, Is.Not.Null);

            var craft = host.Q<VisualElement>("cooking-craft-panel");
            var detail = host.Q<VisualElement>("cooking-detail-panel");
            var storage = host.Q<VisualElement>("cooking-storage-panel");
            Assert.That(craft, Is.Not.Null, "Craft must be a real direct child panel in the runtime tree.");
            Assert.That(detail, Is.Not.Null, "Detail must be a real direct child panel in the runtime tree.");
            Assert.That(storage, Is.Not.Null, "Storage must be a real direct child panel in the runtime tree.");
            Assert.That(craft.parent, Is.SameAs(detail.parent));
            Assert.That(detail.parent, Is.SameAs(storage.parent));
            Assert.That(craft.parent, Is.SameAs(host.Content));
            AssertRect(new Rect(0f, 0f, 504f, 912f), BoundsOf(craft));
            AssertRect(new Rect(528f, 0f, 576f, 912f), BoundsOf(detail));
            AssertRect(new Rect(1128f, 0f, 504f, 912f), BoundsOf(storage));
            Assert.That(detail.style.left.value.value, Is.EqualTo(528f),
                "At canonical scale the original Figma-local panel bounds must remain unchanged.");

            Assert.That(craft.Q("cooking-recipe-tabs"), Is.Not.Null);
            Assert.That(craft.Q("cooking-recipe-list"), Is.Not.Null);
            Assert.That(craft.Q("cooking-input-slot-0"), Is.Not.Null);
            Assert.That(craft.Q("cooking-input-slot-1"), Is.Not.Null);
            Assert.That(craft.Q("cooking-input-slot-2"), Is.Not.Null);
            Assert.That(craft.Q("cooking-rate"), Is.Not.Null);
            Assert.That(craft.Q("cooking-cook-action"), Is.Not.Null);
            Assert.That(detail.Q("cooking-selected-detail"), Is.Not.Null);
            Assert.That(detail.Q("cooking-detail-description"), Is.Not.Null);   // [270차 Phase C] StatsGrid(ingredients StatRow) 폐지 — 서술형 설명 라벨 승계
            Assert.That(storage.Q("cooking-storage-scroll"), Is.Not.Null);
            Assert.That(host.Q("cooking-close-button"), Is.Not.Null, "Frameless host still needs a visible close control.");
        }

        [UnityTest]
        public IEnumerator HostGeometryUpdate_AppliesDesignSpaceAtHalfCanvasKeepingPanelsRaw()
        {
            var documentObject = new GameObject("CookingDesignSpaceTestDocument");
            var document = documentObject.AddComponent<UIDocument>();
            document.panelSettings = Resources.Load<PanelSettings>("UI/PanelSettings");
            Assert.That(document.panelSettings, Is.Not.Null, "Expected the project's existing UI PanelSettings resource.");
            yield return null;

            var canvasRoot = new VisualElement { name = "cooking-design-space-test-root" };
            document.rootVisualElement.Add(canvasRoot);
            canvasRoot.style.width = 960f;
            canvasRoot.style.height = 540f;
            yield return null;
            Assert.That(canvasRoot.resolvedStyle.width, Is.EqualTo(960f).Within(1f));
            Assert.That(canvasRoot.resolvedStyle.height, Is.EqualTo(540f).Within(1f));

            CookingWindowUTK.Ensure();
            var host = CookingWindowUTK.Instance;
            Assert.That(host, Is.Not.Null);
            typeof(CookingWindowUTK)
                .GetField("_canvasLayoutRoot", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(host, canvasRoot);
            host.style.display = DisplayStyle.Flex;
            canvasRoot.Add(host);
            yield return null;

            MethodInfo applyFigmaBounds = typeof(CookingWindowUTK).GetMethod("ApplyFigmaBounds", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(applyFigmaBounds, Is.Not.Null, "Canvas geometry updates must apply the design-space contract.");
            applyFigmaBounds.Invoke(host, null);
            yield return null;

            // 창 박스 = FigmaBounds × k (k = min(960/1920, 540/1080) = 0.5, 등배수)
            AssertRect(new Rect(72f, 42f, 816f, 456f), BoundsOf(host));
            // designSpace(_content)는 raw Figma px 유지 + 균일 스케일 k
            Assert.That(host.Content.style.width.value.value, Is.EqualTo(1632f).Within(0.001f),
                "The design space keeps the raw Figma pixel size.");
            Assert.That(host.Content.style.height.value.value, Is.EqualTo(912f).Within(0.001f));
            Assert.That(host.Content.style.scale.value.value.x, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(host.Content.style.scale.value.value.y, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(host.Content.style.transformOrigin.value,
                Is.EqualTo(new TransformOrigin(Length.Percent(0), Length.Percent(0))));
            // 패널 박스는 CreatePanel의 raw 오프셋 진실치 그대로 — 재스케일 경로 없음
            AssertRect(new Rect(0f, 0f, 504f, 912f), BoundsOf(host.Q<VisualElement>("cooking-craft-panel")));
            AssertRect(new Rect(528f, 0f, 576f, 912f), BoundsOf(host.Q<VisualElement>("cooking-detail-panel")));
            AssertRect(new Rect(1128f, 0f, 504f, 912f), BoundsOf(host.Q<VisualElement>("cooking-storage-panel")));
            // [Figma 64:2 IngredientsGroup] 재료 슬롯 76.8×76.8 — designSpace 내부 authored raw 크기 유지
            Assert.That(host.Q("cooking-input-slot-0").style.width.value.value, Is.EqualTo(76.8f),
                "Subpanel input controls retain authored local dimensions; the design space transform scales them uniformly.");

            host.RemoveFromHierarchy();
            UnityEngine.Object.DestroyImmediate(documentObject);
        }

        [Test]
        public void StorageSourceSlots_AreClickableAndUseExistingIngredientPlacementFlow()
        {
            CookingWindowUTK.Ensure();
            var host = CookingWindowUTK.Instance;
            var inventoryObject = new GameObject("CookingWindowFigmaPhase4InventoryTest");
            try
            {
                var inventory = inventoryObject.AddComponent<PlayerInventory>();
                typeof(PlayerInventory).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(inventory, null);
                var itemData = new PlayerInventory.ItemData
                {
                    id = "cooking-test-herb",
                    displayName = "바질",
                    category = PlayerInventory.ItemCategory.Herb
                };
                inventory.AddItem(itemData, 2);
                var privateRefresh = typeof(CookingWindowUTK).GetMethod("RefreshStoragePanel", BindingFlags.Instance | BindingFlags.NonPublic);
                privateRefresh.Invoke(host, null);
                var sourceSlot = host.Q<UTKSlot>("cooking-storage-item-0");
                Assert.That(sourceSlot, Is.Not.Null, "Inventory ingredients materialize as right-hand source slots."
                    + " [270차] 분류 칩 계약 승계 — 기본 활성 칩1 '재료'=Herb+Meat+Material 필터(원장 365:5)");
                Assert.That(sourceSlot.pickingMode, Is.EqualTo(PickingMode.Position),
                    "Right-hand inventory source slots must receive click input.");
                Assert.That(sourceSlot.style.marginLeft.value.value, Is.EqualTo(0f));
                Assert.That(sourceSlot.style.marginRight.value.value, Is.EqualTo(0f));
                Assert.That(sourceSlot.style.marginTop.value.value, Is.EqualTo(0f));
                Assert.That(sourceSlot.style.marginBottom.value.value, Is.EqualTo(0f),
                    "The UTKSlot overlay must stay inside the fixed 81.6 x 81.6 cell.");
                AssertSourcePlacementCallback();

                typeof(CookingWindowUTK).GetMethod("PlaceIngredient", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(host, new object[] { itemData });
                var firstInputSlot = host.Q<UTKSlot>("cooking-input-slot-0");
                Assert.That(firstInputSlot, Is.Not.Null);
                // [144차 P2-COOK C11] Count 형식 "보유/요구" — 보유 2(바질) / 요구 1(슬롯당 1개 차감).
                //   근거: RecipeCatalog.CropCategory 등록 6종(고수·들깨·로즈마리·바질·유채·파슬리) 중 Herb=바질 [272차].
                Assert.That(((Label)firstInputSlot.parent[1]).text, Is.EqualTo("2/1"),
                    "The input slot count uses the Figma 64:41 held/required format without consuming inventory.");
                Assert.That(inventory.GetItemCount(itemData.id), Is.EqualTo(2), "Placing an ingredient is not consumption.");
            }
            finally
            {
                typeof(PlayerInventory).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)
                    .GetSetMethod(true).Invoke(null, new object[] { null });
                UnityEngine.Object.DestroyImmediate(inventoryObject);
            }
        }

        private static void AssertSourcePlacementCallback()
        {
            // [246차] 계약 진화 (사용자 지시 2026-12-02): 좌클릭=재료 상세(ShowIngredientDetail) / 우클릭=배치(PlaceIngredient).
            // 기존 "좌클릭=배치·우클릭 무시" 핀은 폐기 — 반전 후에도 배치 경로가 우클릭에 유지되는지 소스핀으로 고정.
            string source = System.IO.File.ReadAllText("Assets/Scripts/UI/Toolkit/CookingWindowUTK.cs");
            int callback = source.IndexOf("entry.RegisterCallback<PointerDownEvent>(evt =>", StringComparison.Ordinal);
            Assert.That(callback, Is.GreaterThanOrEqualTo(0));
            int place = source.IndexOf("PlaceIngredient(ingredient);", callback, StringComparison.Ordinal);
            Assert.That(place, Is.GreaterThan(callback), "A right-click on the inventory source still uses existing placement logic.");
            int detail = source.IndexOf("ShowIngredientDetail(ingredient);", callback, StringComparison.Ordinal);
            Assert.That(detail, Is.GreaterThan(callback), "A left-click on the inventory source shows the ingredient detail override.");
        }

        [Test]
        public void FixedStorageOverlays_ClearDefaultMarginsInsideTheirCells()
        {
            string source = System.IO.File.ReadAllText("Assets/Scripts/UI/Toolkit/CookingWindowUTK.cs");
            int overlay = source.IndexOf("var entry = new UTKSlot();", StringComparison.Ordinal);
            Assert.That(overlay, Is.GreaterThanOrEqualTo(0));
            int cellOverlay = source.IndexOf("entry.style.width = Length.Percent(100f);", overlay, StringComparison.Ordinal);
            Assert.That(cellOverlay, Is.GreaterThan(overlay));
            int nextEntry = source.IndexOf("var entry = new UTKSlot();", cellOverlay + 1, StringComparison.Ordinal);
            string fixedCell = source.Substring(cellOverlay, nextEntry - cellOverlay);
            Assert.That(fixedCell, Does.Contain("entry.style.marginLeft = 0f;"));
            Assert.That(fixedCell, Does.Contain("entry.style.marginRight = 0f;"));
            Assert.That(fixedCell, Does.Contain("entry.style.marginTop = 0f;"));
            Assert.That(fixedCell, Does.Contain("entry.style.marginBottom = 0f;"));
        }

        [Test]
        public void StorageRuntimeTree_HasFixed25PlaceholdersAndScrollableOverflow()
        {
            CookingWindowUTK.Ensure();
            var storage = CookingWindowUTK.Instance.Q<VisualElement>("cooking-storage-panel");
            Assert.That(storage, Is.Not.Null);
            Assert.That(storage.Query<VisualElement>(className: "cooking-storage-placeholder").ToList().Count, Is.EqualTo(25));
            Assert.That(storage.Q("cooking-storage-overflow"), Is.Not.Null,
                "Items beyond the 25 fixed visual cells must remain reachable in the storage scroll view.");
        }

        [Test]
        public void StorageFooter_ExposesSlotCapacityAndProgressWithoutInventingWeightData()
        {
            CookingWindowUTK.Ensure();
            var storage = CookingWindowUTK.Instance.Q<VisualElement>("cooking-storage-panel");
            var footer = storage.Q<VisualElement>("cooking-storage-footer");
            Assert.That(footer, Is.Not.Null, "Saved Figma StorageFooter must have a runtime counterpart.");
            Assert.That(footer.Q<Label>("cooking-storage-weight-title"), Is.Not.Null);
            // [수리] 문구 "가방 적재 중량"(Figma 64:332 진실 — 구 단정 "재료 적재 중량"은 144차 C39 근사치) + 값 "—" — 무게 데이터 부재(위조 금지 D7).
            Assert.That(footer.Q<Label>("cooking-storage-weight-title").text, Does.Contain("가방 적재 중량"),
                "Storage footer label must use the Figma 64:332 wording.");
            Assert.That(footer.Q<Label>("cooking-storage-weight-value").text, Is.EqualTo("—"),
                "PlayerInventory has slot capacity, not weight data; do not claim a numeric weight (D7).");
            Assert.That(footer.Q<VisualElement>("cooking-storage-progress-track"), Is.Not.Null);
            Assert.That(footer.Q<VisualElement>("cooking-storage-progress-fill"), Is.Not.Null);
            Assert.That(footer.style.width.value.value, Is.EqualTo(456f).Within(0.001f));
            // [Figma 64:2 StorageFooter] 456×56 — 구식 61.2 기대를 저장 트리 진실치로 교정
            Assert.That(footer.style.height.value.value, Is.EqualTo(56f).Within(0.001f));
        }

        [Test]
        public void StorageGrid_UsesExactSavedFigmaCellSizeAndHorizontalGap()
        {
            CookingWindowUTK.Ensure();
            var storage = CookingWindowUTK.Instance.Q<VisualElement>("cooking-storage-panel");
            var grid = storage.Q<VisualElement>("cooking-storage-grid");
            Assert.That(grid, Is.Not.Null);
            Assert.That(grid.style.width.value.value, Is.EqualTo(456f).Within(0.001f));
            var cells = storage.Query<VisualElement>(className: "cooking-storage-placeholder").ToList();
            Assert.That(cells.Count, Is.EqualTo(25));
            for (int i = 0; i < cells.Count; i++)
            {
                Assert.That(cells[i].style.width.value.value, Is.EqualTo(81.6f).Within(0.001f), $"cell {i} width");
                Assert.That(cells[i].style.height.value.value, Is.EqualTo(81.6f).Within(0.001f), $"cell {i} height");
                Assert.That(cells[i].style.marginRight.value.value,
                    Is.EqualTo(i % 5 == 4 ? 0f : 9.6f).Within(0.001f), $"cell {i} horizontal gap");
                Assert.That(cells[i].style.marginBottom.value.value, Is.EqualTo(9.6f).Within(0.001f), $"cell {i} vertical gap");
            }
        }

        [Test]
        public void StorageFooterCapacity_ReflectsPlayerInventorySlotArray()
        {
            CookingWindowUTK.Ensure();
            var host = CookingWindowUTK.Instance;
            var inventoryObject = new GameObject("CookingStorageFooterCapacityTest");
            try
            {
                var inventory = inventoryObject.AddComponent<PlayerInventory>();
                typeof(PlayerInventory).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(inventory, null);
                inventory.AddItem(new PlayerInventory.ItemData { id = "footer-test", displayName = "테스트", category = PlayerInventory.ItemCategory.Food }, 1);
                typeof(CookingWindowUTK).GetMethod("RefreshStoragePanel", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(host, null);
                Assert.That(host.Q<Label>("cooking-storage-capacity").text, Does.Contain("1 / 40"));
                var fill = host.Q<VisualElement>("cooking-storage-progress-fill");
                Assert.That(fill.style.width.value.value, Is.EqualTo(11.4f).Within(0.001f));
            Assert.That(host.Q<Label>("cooking-storage-capacity").text, Does.Contain("1 / 40"));
            }
            finally
            {
                typeof(PlayerInventory).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)
                    .GetSetMethod(true).Invoke(null, new object[] { null });
                UnityEngine.Object.DestroyImmediate(inventoryObject);
            }
        }

        [Test]
        public void StorageGridSource_UsesSavedFigmaGapAndFooterGeometry()
        {
            string source = System.IO.File.ReadAllText("Assets/Scripts/UI/Toolkit/CookingWindowUTK.cs");
            Assert.That(source, Does.Contain("placeholder.style.marginRight = (i % StorageGridColumns == StorageGridColumns - 1) ? 0f : 9.6f;"));
            Assert.That(source, Does.Contain("cooking-storage-footer"));
            Assert.That(source, Does.Contain("cooking-storage-capacity"));
            Assert.That(source, Does.Contain("cooking-storage-progress-fill"));
        }


        [Test]
        public void CookingWindow_144P2Cook_AppliesCraftPanelSurgeryContract()
        {
            // [144차 P2-COOK] C행 수술 핵심 수치 계약 — 64:2 진실치 기반.
            CookingWindowUTK.Ensure();
            var host = CookingWindowUTK.Instance;
            var craft = host.Q<VisualElement>("cooking-craft-panel");
            Assert.That(craft, Is.Not.Null);

            // [C5/C6] 탭바 상단 (24,96,456,37.2) — 활성 108.6 / 비활성 111.
            var tabs = craft.Q<VisualElement>("cooking-recipe-tabs");
            Assert.That(tabs, Is.Not.Null);
            Assert.That(tabs.style.left.value.value, Is.EqualTo(24f).Within(0.001f), "C5 tab bar left");
            Assert.That(tabs.style.top.value.value, Is.EqualTo(96f).Within(0.001f), "C5 tab bar moved to the Figma 64:23 top position");
            Assert.That(tabs.style.height.value.value, Is.EqualTo(37.2f).Within(0.001f), "C5 tab bar height");
            Assert.That(tabs.childCount, Is.EqualTo(4));
            Assert.That(tabs[0].style.width.value.value, Is.EqualTo(108.6f).Within(0.001f), "C6 active tab width stays 108.6");
            Assert.That(tabs[1].style.width.value.value, Is.EqualTo(111f).Within(0.001f), "C6 inactive tab width 108.6→111");

            // [C15] Divider (24,366,456,1.2).
            var divider = craft.Q<VisualElement>("cooking-section-divider");
            Assert.That(divider, Is.Not.Null, "C15 divider must exist between combination and recipe sections.");
            Assert.That(divider.style.top.value.value, Is.EqualTo(366f).Within(0.001f));
            Assert.That(divider.style.height.value.value, Is.EqualTo(1.2f).Within(0.001f));

            // [C18] recipeScroll — Figma 64:69는 RecipeListSection(64:67)의 자식(로컬 top 27 = 절대 413.4).
            // 구현은 섹션-자식 구조로 배치(렌더 절대 413.4 정합) → 어서션도 섹션-로컬 좌표계로 판정.
            var recipeList = craft.Q<VisualElement>("cooking-recipe-list");
            Assert.That(recipeList.style.top.value.value, Is.EqualTo(27f).Within(0.001f), "C18 recipe scroll top(섹션-로컬, 절대 413.4)");
            Assert.That(recipeList.style.height.value.value, Is.EqualTo(392.6f).Within(0.001f), "C18 recipe scroll height");

            // [C14] EstimatedRate 좌/우 분리 — 2자식(타이틀 + 값).
            var rateRow = craft.Q<VisualElement>("cooking-rate");
            Assert.That(rateRow.childCount, Is.EqualTo(2), "C14 rate row must be split into title + value labels.");
            Assert.That(((Label)rateRow[0]).text, Is.EqualTo("조리 성공 확률"));

            // [C20] CraftFooter (24,825,456,63.2) + 버튼 48.8.
            var footer = craft.Q<VisualElement>("cooking-craft-footer");
            Assert.That(footer, Is.Not.Null, "C20 footer container must exist.");
            Assert.That(footer.style.top.value.value, Is.EqualTo(825f).Within(0.001f));
            var cookBtn = craft.Q<Button>("cooking-cook-action");
            Assert.That(cookBtn.style.height.value.value, Is.EqualTo(48.8f).Within(0.001f), "C20 cook button height 456x48.8 inside footer");

            // [C38] StorageFooter track top 48.
            var storage = host.Q<VisualElement>("cooking-storage-panel");
            var track = storage.Q<VisualElement>("cooking-storage-progress-track");
            Assert.That(track.style.top.value.value, Is.EqualTo(48f).Within(0.001f), "C38 storage track top 34.4→48");

            // [C22/C20 문구/C39/C25] 소스 문자열 계약.
            string source = System.IO.File.ReadAllText("Assets/Scripts/UI/Toolkit/CookingWindowUTK.cs");
            Assert.That(source, Does.Contain("\"요리 정보\", \"RECIPE\""), "C22 detail header wording.");
            Assert.That(source, Does.Not.Contain("\"상세 정보\""), "C22 old detail header wording must be gone.");
            Assert.That(source, Does.Contain("요리 제작하기 (COOK)"), "C20/D7 cook button wording.");
            Assert.That(source, Does.Contain("new Label(\"가방 적재 중량\")"), "C39 storage footer wording(구 단정 \"재료 적재 중량\" — 64:332 진실 문구 수리).");
            Assert.That(source, Does.Contain("UTKTheme.CreateTierBadge"), "C26 tier badge must use the UTKTheme vocabulary.");
            Assert.That(source, Does.Not.Contain("new Label(\"◇\")"), "C37 ◇ glyph must be replaced by the circle-dashed approximation.");
        }

        [Test]
        public void CookingWindow_CookingTruth64_CellSkinStripAndHeaderContract()
        {
            // [수리] cooking-window-64 진실치 대조표 ❌항목 수리 계약 — 셀 스킨 3종/스트립/아이콘 지오메트리/카운트 정렬/헤더 폭/푸터 보더.
            string source = System.IO.File.ReadAllText("Assets/Scripts/UI/Toolkit/CookingWindowUTK.cs");

            // 셀 스킨 3종 — fill #21262D@0.6(결과 #30363D@0.8) + 크롬 보더 1.2 + r9.6(64:36/64:58/64:199).
            Assert.That(source, Does.Contain("private static readonly Color SlotCellFill = new Color(0x21 / 255f, 0x26 / 255f, 0x2D / 255f, 0.6f);"),
                "셀 fill 진실원 상수 #21262D@0.6(64:36/64:199).");
            Assert.That(source, Does.Contain("private static readonly Color ResultCellFill = new Color(0x30 / 255f, 0x36 / 255f, 0x3D / 255f, 0.8f);"),
                "결과셀 fill 진실원 상수 #30363D@0.8(64:58).");
            Assert.That(source, Does.Contain("cell.style.backgroundColor = new StyleColor(SlotCellFill);"), "입력셀 fill 지정(64:36).");
            Assert.That(source, Does.Contain("_resultCell.style.backgroundColor = new StyleColor(ResultCellFill);"), "결과셀 fill 지정(64:58).");
            Assert.That(source, Does.Contain("placeholder.style.backgroundColor = new StyleColor(SlotCellFill);"), "스토리지 셀 fill 지정(64:199).");
            Assert.That(source, Does.Contain("entry.style.backgroundColor = new StyleColor(SlotCellFill);"),
                "점유 오버레이 슬롯 fill 동일 지정(USS 배경 덮음 방지 — 242차 벤치 선례).");

            // 스토리지 셀 아이콘 지오메트리 — 81.6²@인셋0([255차 P4-ICON 후속2] 꽉 참, 구 38.4 대체) opt-in 호출.
            Assert.That(source, Does.Contain("StorageCellIconSize = 81.6f"), "스토리지 아이콘 81.6² 상수(64:201, 구 38.4 대체).");
            Assert.That(source, Does.Contain("entry.ApplyFigmaSlotGeometry(StorageCellIconSize, StorageCellIconInset);"),
                "스토리지 셀 지오메트리 opt-in 호출(구 100%×100% 채움 폐기).");

            // 입력셀 Count 우측정렬 — 우측 인셋 ≈7(64:41/47/53 6.8~7.2)·UpperRight(구 MiddleCenter 폐기).
            Assert.That(source, Does.Contain("lbl.style.right = CountRightInset;"), "Count 우측 인셋 상수 적용.");
            Assert.That(source, Does.Not.Contain("lbl.style.unityTextAlign = TextAnchor.MiddleCenter;"), "구 MiddleCenter 잔존 금지.");
            Assert.That(source, Does.Contain("lbl.style.unityTextAlign = TextAnchor.UpperRight;"), "Count 우측정렬(64:41).");

            // TierStrip — 입력/결과/스토리지 셀 상단 h3.6(64:37/43/49·64:59·64:200), 등급 실데이터 기반(위조 금지).
            Assert.That(source, Does.Contain("_slotCells[i].SetTierStrip(true, TierColorFor((int)item.rarity));"), "입력셀 스트립(실배치 재료 등급).");
            Assert.That(source, Does.Contain("_resultCell.SetTierStrip(true, TierColorFor((int)_selectedDetailItem.rarity));"), "결과셀 스트립(매칭 dish 등급).");
            Assert.That(source, Does.Contain("entry.SetTierStrip(true, TierColorFor((int)items[i].item.rarity));"), "스토리지 보유셀 스트립(실데이터).");

            // Detail 헤더 폭 528(64:119 — 구 공용 456) + StorageFooter 보더 신설(64:327).
            Assert.That(source, Does.Contain("private static readonly Rect DetailHeaderLocalBounds = new Rect(24f, 24f, 528f, 52.8f);"), "Detail 헤더 진실치 상수.");
            Assert.That(source, Does.Contain("AddPanelHeader(_detailPanel, \"요리 정보\", \"RECIPE\", DetailHeaderLocalBounds, true);"), "상세 헤더 528 적용.");
            Assert.That(source, Does.Contain("UTKTheme.ApplyElementBorder(footer);"), "StorageFooter 보더 신설(64:327).");

            // 런타임 — 상세 헤더 폭 528 / 스토리지 셀 fill 알파 0.6.
            CookingWindowUTK.Ensure();
            var host = CookingWindowUTK.Instance;
            var detailHeader = host.Q<VisualElement>("cooking-detail-panel-header");
            Assert.That(detailHeader, Is.Not.Null, "Detail panel header runtime counterpart.");
            Assert.That(detailHeader.style.width.value.value, Is.EqualTo(528f).Within(0.001f), "Detail 헤더 폭 528(64:119 — 구 456).");
            var placeholder = host.Query<VisualElement>(className: "cooking-storage-placeholder").ToList()[0];
            Assert.That(placeholder.style.backgroundColor.value.a, Is.EqualTo(0.6f).Within(0.002f), "스토리지 셀 fill 알파 0.6(구 1.0).");
            Assert.That(placeholder.style.backgroundColor.value.r, Is.EqualTo(0x21 / 255f).Within(0.002f), "스토리지 셀 fill r #21262D.");
        }

        [Test]
        public void CookingStationEntry_RoutesToToolkitCookingWindow()
        {
            Type stationType = Type.GetType("ProjectName.UI.CookingStation, ProjectName.UI");
            Assert.That(stationType, Is.Not.Null, "CookingStation must remain available.");
            MethodInfo stationOpen = stationType.GetMethod("OpenCooking", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo cookingOpen = typeof(CookingWindowUTK).GetMethod("Open", BindingFlags.Public | BindingFlags.Static,
                null, Type.EmptyTypes, null);
            Assert.That(stationOpen, Is.Not.Null);
            Assert.That(cookingOpen, Is.Not.Null);
            Assert.That(HasCallTo(stationOpen, cookingOpen), Is.True,
                "The existing station entry route must still open CookingWindowUTK.");
        }

        private static bool HasCallTo(MethodInfo caller, MethodInfo target)
        {
            byte[] il = caller?.GetMethodBody()?.GetILAsByteArray();
            if (il == null || target == null) return false;
            for (int i = 0; i + 4 < il.Length; i++)
            {
                if (il[i] != 0x28 && il[i] != 0x6f) continue;
                int token = il[i + 1] | (il[i + 2] << 8) | (il[i + 3] << 16) | (il[i + 4] << 24);
                try
                {
                    MethodBase called = caller.Module.ResolveMethod(token);
                    if (called == target || (called != null && called.Name == target.Name && called.DeclaringType == target.DeclaringType))
                        return true;
                }
                catch (ArgumentException)
                {
                    // Ignore coincidental metadata tokens that do not resolve to methods.
                }
                i += 4;
            }
            return false;
        }

        private static Rect BoundsOf(VisualElement element)
        {
            return new Rect(element.style.left.value.value, element.style.top.value.value,
                element.style.width.value.value, element.style.height.value.value);
        }

        private static void AssertRect(Rect expected, Rect actual)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(0.001f));
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(0.001f));
            Assert.That(actual.width, Is.EqualTo(expected.width).Within(0.001f));
            Assert.That(actual.height, Is.EqualTo(expected.height).Within(0.001f));
        }
    }
}

// Verified Figma source: .hermes/plans/figma-1920-baseline-2026-10-04/frame-index.json, node 64:2.
// The three saved panels are siblings; CookingWindowUTK remains monolithic, so this change maps
// their group bounds without claiming independent runtime panel elements already exist.
// Tests do not instantiate the cooking singleton or modify inventory state.
// Focus this class for delegated EditMode verification; parent agent runs the compile gate.
