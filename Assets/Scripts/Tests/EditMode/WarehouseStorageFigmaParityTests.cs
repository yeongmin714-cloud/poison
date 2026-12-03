using System.Reflection;
using NUnit.Framework;
using ProjectName.UI.Toolkit;
using UnityEngine;
using UnityEngine.UIElements;

namespace ProjectName.Tests.EditMode
{
    public sealed class WarehouseStorageFigmaParityTests
    {
        private WarehouseWindowUTK _window;

        [SetUp]
        public void SetUp()
        {
            _window = (WarehouseWindowUTK)typeof(WarehouseWindowUTK)
                .GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null, System.Type.EmptyTypes, null)
                .Invoke(null);
        }

        [TearDown]
        public void TearDown()
        {
            if (_window != null)
                _window.Hide();
        }

        [Test]
        public void StoragePanel_UsesFramelessChromeAndSingleFigmaHeader()
        {
            Assert.That(_window.IsFrameless, Is.True);
            Assert.That(_window.Q<Label>("storage-title")?.text, Is.EqualTo("창고"));
            Assert.That(_window.Q<Label>("storage-subtitle")?.text, Is.EqualTo("BASE DEPOSIT"));
            Assert.That(_window.Q<Button>("storage-close"), Is.Not.Null);
            Assert.That(_window.Q("TitleBar").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(_window.Q<Label>("storage-title").style.fontSize.value.value, Is.EqualTo(24f).Within(0.001f));
            Assert.That(_window.Q("StorageCornerTL").style.left.value.value, Is.EqualTo(0f).Within(0.001f));
            Assert.That(_window.Q("StorageCornerTR").style.left.value.value, Is.EqualTo(489.6f).Within(0.01f));
            Assert.That(_window.Q<VisualElement>("StorageFooter").style.top.value.value, Is.EqualTo(713f).Within(0.001f));
            Assert.That(_window.Q<Button>("StoreAll").style.backgroundColor.value.a, Is.EqualTo(0.05882353f).Within(0.001f));
            Assert.That(_window.Q<Button>("RetrieveAll").style.borderTopLeftRadius.value.value, Is.EqualTo(7.2f).Within(0.001f));
        }

        [Test]
        public void StoragePanel_HasFigmaStatsAndBulkActionLabelsWithoutCategoryTabs()
        {
            Invoke("RefreshCapacity");
            Assert.That(_window.Q<Label>("storage-availability")?.style.fontSize.value.value, Is.EqualTo(14.4f).Within(0.001f));
            Assert.That(_window.Q<Label>("storage-availability")?.text, Is.EqualTo("보관 가능"));
            Assert.That(_window.Q<Label>("storage-capacity")?.text, Does.Contain("사용 슬롯: 0 / 20"));
            MethodInfo capacityLayout = typeof(WarehouseWindowUTK).GetMethod(
                "ApplyCapacityLabelLayout", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(capacityLayout, Is.Not.Null);
            capacityLayout.Invoke(null, new object[] { _window.Q<Label>("storage-capacity"), 1f, 1f });
            Assert.That(_window.Q<Label>("storage-capacity").style.position.value, Is.EqualTo(Position.Absolute));
            Assert.That(_window.Q<Label>("storage-capacity").style.right.value.value, Is.EqualTo(0f).Within(0.001f));
            Assert.That(_window.Q<Button>("StoreAll")?.text, Is.EqualTo("전부 보관하기"));
            Assert.That(_window.Q<Button>("RetrieveAll")?.text, Is.EqualTo("전부 꺼내기"));
            Assert.That(_window.Q("StorageTabs"), Is.Null, "Figma 15:4 has no warehouse category tab strip.");
            Assert.That(_window.Q<Label>("TerritoryButton"), Is.Not.Null);
        }

        [Test]
        public void StoragePanel_RendersSixRowsOfFiveSlotsEvenWhenWarehouseCapacityIsTwenty()
        {
            Invoke("RefreshWarehouseGrid");
            var slots = _window.Query<UTKSlot>(className: "utk-slot").ToList();
            Assert.That(slots, Has.Count.EqualTo(30));
            Assert.That(slots[0].style.width.value.value, Is.EqualTo(81.6f).Within(0.001f));
            Assert.That(slots[0].style.height.value.value, Is.EqualTo(81.6f).Within(0.001f));
            Assert.That(InventoryClusterPanelRegions.CellGap, Is.EqualTo(9.6f).Within(0.001f));
            Assert.That(InventoryClusterPanelRegions.GetStorageGridContentHeight(30), Is.EqualTo(537.6f).Within(0.01f));
            Assert.That(slots[0].Q<VisualElement>("Icon").style.position.value, Is.EqualTo(Position.Absolute));
            // [243차] Figma 빈셀 = 프레임+상단 스트립만 — WarehouseEmptyMark 대시 글리프 삭제(자식 0 진실).
            Assert.That(slots[0].Q("WarehouseEmptyMark"), Is.Null, "[243차] Empty slot must not render a dashed glyph (Figma empty cell = frame + tier strip only).");
            Assert.That(slots[0].Q("WarehouseTierStrip"), Is.Not.Null, "Figma cells show a narrow rarity strip.");
        }

        [Test]
        public void StoragePanel_UsesFigmaRootBoundsAndHasCornerDecalsAndFooter()
        {
            Assert.That(_window.style.width.value.value, Is.EqualTo(504f).Within(0.001f));
            Assert.That(_window.style.height.value.value, Is.EqualTo(912f).Within(0.001f));
            Assert.That(_window.style.position.value, Is.EqualTo(Position.Absolute));
            Assert.That(_window.style.left.value.value, Is.EqualTo(2f * FigmaCanvasLayout.CanvasWidth / 3f + 8f).Within(0.001f));
            Assert.That(_window.style.top.value.value, Is.EqualTo(UTKThreeColumnLayout.TopMargin).Within(0.001f));
            Assert.That(_window.Q("WarehouseGridViewport"), Is.Not.Null);
            Assert.That(_window.Q("StorageHeader"), Is.Not.Null);
            Assert.That(_window.Q("StorageFooter"), Is.Not.Null);
            Assert.That(_window.Q("StorageCornerTL"), Is.Not.Null);
            Assert.That(_window.Q("StorageCornerTR"), Is.Not.Null);
            Assert.That(_window.Q("StorageCornerBL"), Is.Not.Null);
            Assert.That(_window.Q("StorageCornerBR"), Is.Not.Null);
        }

        [Test]
        public void StoragePanel_BodyLayoutUsesPanelLocalFigmaRegionsAndKeepsSixRowsInViewport()
        {
            Invoke("ApplyStorageBodyLayout");
            var root = UIToolkitBootstrap.UIRoot;
            Vector2 rootSize = root != null
                ? new Vector2(root.resolvedStyle.width, root.resolvedStyle.height)
                : Vector2.zero;
            if (rootSize.x <= 0f || rootSize.y <= 0f)
                rootSize = FigmaCanvasLayout.CanonicalCanvasSize;

            AssertScaledRect(InventoryClusterPanelRegions.StorageHeaderBody, rootSize, _window.Q("StorageHeader").style);
            AssertScaledRect(InventoryClusterPanelRegions.StorageStatsBody, rootSize, _window.Q("StorageStats").style);
            AssertScaledRect(InventoryClusterPanelRegions.StorageGridBody, rootSize, _window.Q("StorageColumns").style);
            AssertScaledRect(InventoryClusterPanelRegions.StorageFooterBody, rootSize, _window.Q("StorageFooter").style);
            AssertScaledRect(InventoryClusterPanelRegions.StoreAllButtonBody, rootSize, _window.Q<Button>("StoreAll").style);
            AssertScaledRect(InventoryClusterPanelRegions.RetrieveAllButtonBody, rootSize, _window.Q<Button>("RetrieveAll").style);

            float sx = rootSize.x / FigmaCanvasLayout.CanvasWidth;
            float sy = rootSize.y / FigmaCanvasLayout.CanvasHeight;
            var viewport = _window.Q<ScrollView>("WarehouseGridViewport");
            Assert.That(viewport.style.position.value, Is.EqualTo(Position.Absolute));
            Assert.That(viewport.style.left.value.value, Is.EqualTo(0f).Within(0.001f));
            Assert.That(viewport.style.top.value.value, Is.EqualTo(0f).Within(0.001f));
            Assert.That(viewport.style.width.value.value, Is.EqualTo(InventoryClusterPanelRegions.StorageGridBody.width * sx).Within(0.001f));
            Assert.That(viewport.style.height.value.value, Is.EqualTo(InventoryClusterPanelRegions.StorageGridBody.height * sy).Within(0.001f));
        }

        [Test]
        public void StoragePanel_CornerDecalsScalePositionAndStrokeAxesIndependently()
        {
            MethodInfo layout = typeof(WarehouseWindowUTK).GetMethod(
                "ApplyCornerDecalLayout",
                BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                new[] { typeof(float), typeof(float) },
                null);
            Assert.That(layout, Is.Not.Null);
            Assert.That(layout.IsStatic, Is.False, "Production scales each panel instance's own corner decals.");
            layout.Invoke(_window, new object[] { 0.5f, 0.75f });

            VisualElement topRight = _window.Q("StorageCornerTR");
            Assert.That(topRight.style.left.value.value, Is.EqualTo(244.8f).Within(0.001f));
            Assert.That(topRight.style.width.value.value, Is.EqualTo(7.2f).Within(0.001f));
            Assert.That(topRight.style.height.value.value, Is.EqualTo(10.8f).Within(0.001f));
            Assert.That(topRight[0].style.width.value.value, Is.EqualTo(6f).Within(0.001f));
            Assert.That(topRight[0].style.height.value.value, Is.EqualTo(1.35f).Within(0.001f));
            Assert.That(topRight[0].style.left.value.value, Is.EqualTo(1.2f).Within(0.001f));
            Assert.That(topRight[1].style.width.value.value, Is.EqualTo(0.9f).Within(0.001f));
            Assert.That(topRight[1].style.height.value.value, Is.EqualTo(9f).Within(0.001f));
            Assert.That(topRight[1].style.left.value.value, Is.EqualTo(6.3f).Within(0.001f));

            VisualElement bottomLeft = _window.Q("StorageCornerBL");
            Assert.That(bottomLeft.style.top.value.value, Is.EqualTo(673.2f).Within(0.001f));
            Assert.That(bottomLeft[0].style.top.value.value, Is.EqualTo(9.45f).Within(0.001f));
            Assert.That(bottomLeft[1].style.top.value.value, Is.EqualTo(1.8f).Within(0.001f));
        }

        [Test]
        public void StoragePanel_SlotDecorationScalesHorizontalAndVerticalMetricsSeparately()
        {
            var slot = new UTKSlot();
            MethodInfo styleSlot = typeof(WarehouseWindowUTK).GetMethod(
                "StyleWarehouseSlot",
                BindingFlags.Static | BindingFlags.NonPublic,
                null,
                new[] { typeof(VisualElement), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float) },
                null);
            Assert.That(styleSlot, Is.Not.Null);
            styleSlot.Invoke(null, new object[] { slot, 0.5f, 0.75f, 10.8f, 16.2f, 19.2f, 28.8f });

            Assert.That(slot.Q<VisualElement>("Icon").style.left.value.value, Is.EqualTo(10.8f).Within(0.001f));
            Assert.That(slot.Q<VisualElement>("Icon").style.top.value.value, Is.EqualTo(16.2f).Within(0.001f));
            Assert.That(slot.Q<VisualElement>("Icon").style.width.value.value, Is.EqualTo(19.2f).Within(0.001f));
            Assert.That(slot.Q<VisualElement>("Icon").style.height.value.value, Is.EqualTo(28.8f).Within(0.001f));
            // [243차] 스트로크 진실원 1.2(raw) — 단위 규약: Figma raw × k 스케일(0.5/0.75)
            Assert.That(slot.style.borderLeftWidth.value, Is.EqualTo(0.6f).Within(0.001f), "[243차] 1.2×0.5=0.6.");
            Assert.That(slot.style.borderTopWidth.value, Is.EqualTo(0.9f).Within(0.001f), "[243차] 1.2×0.75=0.9.");
            Assert.That(slot.style.borderTopLeftRadius.value.value, Is.EqualTo(4.8f).Within(0.001f));
            // [243차] 카운트 우측정렬 진실원(raw 7.6/4.6/17/13.2) × 스케일 — left/top 핀 폐기
            Assert.That(slot.Q<Label>("Count").style.left.keyword, Is.EqualTo(StyleKeyword.Auto), "[243차] 구 left 좌표 상쇄.");
            Assert.That(slot.Q<Label>("Count").style.right.value.value, Is.EqualTo(3.8f).Within(0.001f), "[243차] 7.6×0.5=3.8.");
            Assert.That(slot.Q<Label>("Count").style.bottom.value.value, Is.EqualTo(3.45f).Within(0.001f), "[243차] 4.6×0.75=3.45.");
            Assert.That(slot.Q<Label>("Count").style.height.value.value, Is.EqualTo(12.75f).Within(0.001f), "[243차] 17×0.75=12.75.");
            Assert.That(slot.Q<Label>("Count").style.fontSize.value.value, Is.EqualTo(9.9f).Within(0.001f), "[243차] 13.2×0.75=9.9.");
            Assert.That(slot.Q<Label>("Count").style.unityFontStyleAndWeight.value, Is.EqualTo(FontStyle.Normal), "[243차] fw500 → Normal.");
            Assert.That(slot.Q("WarehouseTierStrip").style.width.value.value, Is.EqualTo(40.8f).Within(0.001f));
            Assert.That(slot.Q("WarehouseTierStrip").style.height.value.value, Is.EqualTo(2.7f).Within(0.001f));
        }

        [Test]
        public void PlayerCastleLighting_UsesLowWarmAmbientAndRestrainedLightsForIndoorMood()
        {
            Color previousAmbient = RenderSettings.ambientLight;
            UnityEngine.Rendering.AmbientMode previousAmbientMode = RenderSettings.ambientMode;
            GameObject room = ProjectName.Systems.PlayerCastleInteriorBuilder.BuildPlayerCastleInterior("Empire", 0);
            try
            {
                // [2026-10-12 46차 사용자 요구 — "실내씬도 조금 더 밝게"] 앰비언트 base(0.10/0.075/0.055)×2.6 → 상한 동행 갱신.
                Assert.That(RenderSettings.ambientLight.r, Is.LessThanOrEqualTo(0.26f));
                Assert.That(RenderSettings.ambientLight.g, Is.LessThanOrEqualTo(0.20f));
                Assert.That(RenderSettings.ambientLight.b, Is.LessThanOrEqualTo(0.15f));
                int lightCount = 0;
                bool foundWarmSource = false;
                foreach (Light light in room.GetComponentsInChildren<Light>(true))
                {
                    lightCount++;
                    // [2026-10-12 46차 밝기 상향] 최대 강도 2.4·반경 7 — 중앙 랜턴 상향 동행.
                    // [2026-10-12 48차] 플리커 상한 1.2배까지 봉우리 허용(2.4×1.2=2.88 → 계약 2.9).
                    Assert.That(light.intensity, Is.LessThanOrEqualTo(2.9f), $"{light.name} should remain an understated accent");
                    Assert.That(light.range, Is.LessThanOrEqualTo(7f), $"{light.name} should not wash the room uniformly");
                    Assert.That(RenderSettings.ambientMode, Is.EqualTo(UnityEngine.Rendering.AmbientMode.Flat));
                    if (light.color.r > light.color.b && light.intensity > 0f)
                        foundWarmSource = true;
                }
                Assert.That(lightCount, Is.GreaterThan(0));
                Assert.That(foundWarmSource, Is.True);
            }
            finally
            {
                RenderSettings.ambientLight = previousAmbient;
                RenderSettings.ambientMode = previousAmbientMode;
                Object.DestroyImmediate(room);
            }
        }

        private void Invoke(string methodName)
        {
            MethodInfo method = typeof(WarehouseWindowUTK).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(_window, null);
        }

        private static void AssertScaledRect(Rect figmaRect, Vector2 rootSize, IStyle actual)
        {
            Rect expected = FigmaCanvasLayout.ScaleRect(figmaRect, rootSize);
            Assert.That(actual.position.value, Is.EqualTo(Position.Absolute));
            Assert.That(actual.left.value.value, Is.EqualTo(expected.x).Within(0.001f));
            Assert.That(actual.top.value.value, Is.EqualTo(expected.y).Within(0.001f));
            Assert.That(actual.width.value.value, Is.EqualTo(expected.width).Within(0.001f));
            Assert.That(actual.height.value.value, Is.EqualTo(expected.height).Within(0.001f));
        }
    }
}
