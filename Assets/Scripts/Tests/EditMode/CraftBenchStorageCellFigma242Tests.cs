using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.UI.Toolkit;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [242차→243차] 크래프트 벤치 저장고 그리드 셀 내부 — Figma 64:337 진실치 핀(2026-12-02 라이브 실측).
    /// 셀 프레임(r9.6 · fill #21262D@0.60 · stroke #30363D@0.50 1.2px) · 슬롯 아이콘 81.6²(인셋 0 — [255차 P4-ICON 후속2] 꽉 참 계약, 구 38.4 대체) ·
    /// 카운트 텍스트 박스 — [243차] 우측정렬 진실원(right 7.6/bottom 4.6/h 17, Figma 64:36; 원점 (57.6,60)은 기록용 유지).
    /// 소스 문자열 핀(기존 Figma 테스트 규약) + 진실원 상수 단정 +
    /// UTKSlot opt-in API 행위 단정(미호출 시 기존 렌더 무변화).
    /// 그리드 뼈대(StorageCellSize/Gap/마진식)는 [144차] 확정치 — 회귀 방지 핀 포함.
    /// </summary>
    public class CraftBenchStorageCellFigma242Tests
    {
        private const string BasePath = "Assets/Scripts/UI/Toolkit/CraftBenchBaseUTK.cs";
        private const string ControlsPath = "Assets/Scripts/UI/Toolkit/UTKControls.cs";

        [Test]
        public void TruthConstants_MatchFigma64337()
        {
            Assert.That(CraftBenchBaseUTK.StorageCellRadius, Is.EqualTo(9.6f).Within(0.001f), "셀 프레임 r9.6.");
            // [255차 P4-ICON 후속2] 진실원 상수 갱신 — StorageSlotIconSize 81.6(구 38.4 대체)
            Assert.That(CraftBenchBaseUTK.StorageSlotIconSize, Is.EqualTo(81.6f).Within(0.001f), "아이콘 박스 81.6²(구 38.4 대체).");
            Assert.That(CraftBenchBaseUTK.StorageSlotIconInset, Is.EqualTo(0f).Within(0.001f), "[255차 P4-ICON] 아이콘 인셋 0(꽉 참 — 구 21.6 대체).");
            // [255차 P4-ICON] 구 균등 중앙 합동 핀(21.6+38.4+21.6=81.6) 철회 — 인셋 0 꽉 참 계약으로 대체(사용자 지시 255차).
            Assert.That(CraftBenchBaseUTK.StorageCountPosX, Is.EqualTo(57.6f).Within(0.001f), "카운트 원점 x 57.6.");
            Assert.That(CraftBenchBaseUTK.StorageCountPosY, Is.EqualTo(60f).Within(0.001f), "카운트 원점 y 60.");
            Assert.That(CraftBenchBaseUTK.StorageCountPos, Is.EqualTo(new Vector2(57.6f, 60f)), "카운트 원점 벡터 (57.6,60).");
            // Figma 반투명은 paint.opacity → Unity color.a 동치(Color32 퍼센트 아님)
            Assert.That(CraftBenchBaseUTK.StorageCellFill.r, Is.EqualTo(0x21 / 255f).Within(0.002f), "fill r #21262D.");
            Assert.That(CraftBenchBaseUTK.StorageCellFill.g, Is.EqualTo(0x26 / 255f).Within(0.002f), "fill g.");
            Assert.That(CraftBenchBaseUTK.StorageCellFill.b, Is.EqualTo(0x2D / 255f).Within(0.002f), "fill b.");
            Assert.That(CraftBenchBaseUTK.StorageCellFill.a, Is.EqualTo(0.60f).Within(0.002f), "fill a 0.60(paint.opacity).");
            Assert.That(CraftBenchBaseUTK.StorageCellStroke.r, Is.EqualTo(0x30 / 255f).Within(0.002f), "stroke r #30363D.");
            Assert.That(CraftBenchBaseUTK.StorageCellStroke.g, Is.EqualTo(0x36 / 255f).Within(0.002f), "stroke g.");
            Assert.That(CraftBenchBaseUTK.StorageCellStroke.b, Is.EqualTo(0x3D / 255f).Within(0.002f), "stroke b.");
            Assert.That(CraftBenchBaseUTK.StorageCellStroke.a, Is.EqualTo(0.50f).Within(0.002f), "stroke a 0.50.");
            Assert.That(CraftBenchBaseUTK.StorageCellStrokeWidth, Is.EqualTo(1.2f).Within(0.001f), "스트로크 1.2px.");
        }

        [Test]
        public void GridSkeleton_Unchanged_StorageCellSizeGapAndMargins()
        {
            // [회귀 방지] 그리드 뼈대(간격/크기/마진식)는 [144차] 확정치 — 본 차 수리로 건드리지 않음을 원문 핀.
            Assert.That(CraftBenchBaseUTK.StorageCellSize, Is.EqualTo(81.6f).Within(0.001f));
            Assert.That(CraftBenchBaseUTK.StorageCellGap, Is.EqualTo(9.6f).Within(0.001f));
            string src = File.ReadAllText(BasePath);
            Assert.That(src, Does.Contain(
                "cell.style.marginRight = i % StorageColumnCount == StorageColumnCount - 1 ? 0f : StorageCellGap"),
                "마진식 — 말행 0/나머지 gap 불변.");
            Assert.That(src, Does.Contain("cell.style.marginBottom = i >= StorageCellCount - StorageColumnCount ? 0f : StorageCellGap"), "[253차 P-B] 행간 하단 gap 유지 + 말행 절단(6행 총합 537.6 == StorageGridBounds.height).");
            Assert.That(src, Does.Contain("cell.style.width = StorageCellSize"), "셀 크기 원문 불변.");
            Assert.That(src, Does.Not.Contain("cell.style.marginRight = StorageCellGap;"), "균일 마진 폐기 재도입 금지.");
        }

        [Test]
        public void StorageCellFrame_EmptyAndOccupied_UsesFigmaTruthSourcePins()
        {
            string src = File.ReadAllText(BasePath);
            // 빈 셀 프레임 — r9.6 / fill / stroke 원문 핀
            Assert.That(src, Does.Contain("cell.style.backgroundColor = new StyleColor(StorageCellFill)"),
                "빈 셀 fill #21262D@0.60.");
            Assert.That(src, Does.Contain("UTKTheme.ApplyElementBorder(cell, StorageCellStroke, StorageCellStrokeWidth)"),
                "빈 셀 스트로크 #30363D@0.50 1.2px.");
            Assert.That(src, Does.Contain("UTKTheme.ApplyRadius(cell, StorageCellRadius)"), "빈 셀 r9.6.");
            // 점유 셀 — 슬롯(자식 100%)도 동일 프레임 스타일 인스턴스 지정(USS 배경 덮음 방지)
            Assert.That(src, Does.Contain("slot.style.backgroundColor = new StyleColor(StorageCellFill)"),
                "점유 슬롯 fill 동일 지정.");
            Assert.That(src, Does.Contain("UTKTheme.ApplyElementBorder(slot, StorageCellStroke, StorageCellStrokeWidth)"),
                "점유 슬롯 스트로크 동일 지정.");
            Assert.That(src, Does.Contain("UTKTheme.ApplyRadius(slot, StorageCellRadius)"), "점유 슬롯 r9.6 동일 지정.");
        }

        [Test]
        public void RefreshStorage_AppliesFigmaSlotGeometry_OptInCall()
        {
            string src = File.ReadAllText(BasePath);
            Assert.That(src, Does.Contain(
                "slot.ApplyFigmaSlotGeometry(StorageSlotIconSize, StorageSlotIconInset, CountRightInset, CountBottomInset)"),
                "점유 슬롯 opt-in 지오메트리 호출(우측정렬 진실원 상수 인자 — [243차] API화).");
        }

        [Test]
        public void UTKSlot_ApplyFigmaSlotGeometry_IsOptInOnlyVocabulary()
        {
            string controls = File.ReadAllText(ControlsPath);
            Assert.That(controls, Does.Contain("public void ApplyFigmaSlotGeometry("),
                "UTKSlot opt-in 지오메트리 어휘 존재.");
            // opt-in 격리 — 호출부는 크래프트 베이스·요리([243차])·인벤([244차])·연금/장비 crafting-panel([259차] 승계)뿐(정의 파일 제외). 나머지 기존 창(loot/shop/warehouse) 무호출.
            // [244차] 계약 진화 — 사용자 승인으로 인벤 가방 셀 호출부 추가.
            var touched = new List<string>();
            foreach (var file in Directory.GetFiles("Assets/Scripts/UI/Toolkit", "*.cs"))
            {
                string text = File.ReadAllText(file);
                if (text.Contains("ApplyFigmaSlotGeometry")) touched.Add(Path.GetFileName(file));
            }
            Assert.That(touched, Is.EquivalentTo(new[] { "CraftBenchBaseUTK.cs", "UTKControls.cs", "CookingWindowUTK.cs", "InventoryWindowUTK.cs", "AlchemyCraftingPanelUTK.cs", "WeaponCraftingPanelUTK.cs" }),
                "opt-in API 파급 겉필기 — 정의(UTKControls), 크래프트 베이스·요리([243차])·인벤([244차])·연금/장비 crafting-panel([259차 §4] 승계 신규 호출부)만.");
        }

        [Test]
        public void UTKSlot_OptInGeometry_IconCenteredAndCountRightAligned()
        {
            // 미호출 — 기존 렌더 무변화(호스트 flexGrow 1, 카운트 flex 흐름)
            var untouched = new UTKSlot();
            Assert.That(untouched.IconHost.style.flexGrow.value, Is.EqualTo(1f), "미호출 시 기존 flexGrow 1 유지.");
            Assert.That(untouched.Q<Label>("Count").style.position.value, Is.EqualTo(Position.Relative),
                "미호출 시 카운트는 기존 flex 흐름.");

            // opt-in 호출 — 아이콘 81.6² + 인셋 0 4면([255차 P4-ICON 후속2] 꽉 참, 구 38.4 대체), 카운트 우측정렬 진실원([243차] Figma 64:36 right 7.6/bottom 4.6/h 17)
            var slot = new UTKSlot();
            slot.style.width = CraftBenchBaseUTK.StorageCellSize;
            slot.style.height = CraftBenchBaseUTK.StorageCellSize;
            slot.ApplyFigmaSlotGeometry(CraftBenchBaseUTK.StorageSlotIconSize, CraftBenchBaseUTK.StorageSlotIconInset,
                CraftBenchBaseUTK.CountRightInset, CraftBenchBaseUTK.CountBottomInset);
            var icon = slot.IconHost;
            // [255차 P4-ICON 후속2] 호스트 실측 핀 갱신 — 81.6(구 38.4 대체)
            Assert.That(icon.style.width.value.value, Is.EqualTo(81.6f).Within(0.001f), "호스트 폭 81.6(구 38.4 대체).");
            Assert.That(icon.style.height.value.value, Is.EqualTo(81.6f).Within(0.001f), "호스트 높이 81.6(구 38.4 대체).");
            Assert.That(icon.style.marginLeft.value.value, Is.EqualTo(0f).Within(0.001f), "[255차 P4-ICON] 인셋 좌 0.");
            Assert.That(icon.style.marginRight.value.value, Is.EqualTo(0f).Within(0.001f), "[255차 P4-ICON] 인셋 우 0.");
            Assert.That(icon.style.marginTop.value.value, Is.EqualTo(0f).Within(0.001f), "[255차 P4-ICON] 인셋 상 0.");
            Assert.That(icon.style.marginBottom.value.value, Is.EqualTo(0f).Within(0.001f), "[255차 P4-ICON] 인셋 하 0.");
            Assert.That(icon.style.flexGrow.value, Is.EqualTo(0f), "호스트 과잉 성장 차단(flexGrow 0).");
            var count = slot.Q<Label>("Count");
            Assert.That(count.style.position.value, Is.EqualTo(Position.Absolute), "카운트 absolute 전환.");
            Assert.That(count.style.left.keyword, Is.EqualTo(StyleKeyword.Auto), "[243차] 구 left 좌표 상쇄(멱등).");
            Assert.That(count.style.top.keyword, Is.EqualTo(StyleKeyword.Auto), "[243차] 구 top 좌표 상쇄(멱등).");
            Assert.That(count.style.right.value.value, Is.EqualTo(7.6f).Within(0.001f), "카운트 right 7.6(64:36).");
            Assert.That(count.style.bottom.value.value, Is.EqualTo(4.6f).Within(0.001f), "카운트 bottom 4.6(64:36).");
            Assert.That(count.style.height.value.value, Is.EqualTo(17f).Within(0.001f), "카운트 박스 높이 17.");
            Assert.That(count.style.unityTextAlign.value, Is.EqualTo(TextAnchor.MiddleRight), "카운트 우측정렬.");
            Assert.That(count.style.marginLeft.value.value, Is.EqualTo(0f).Within(0.001f), "USS margin 상쇄(원점 오염 제거).");
        }
    }
}
