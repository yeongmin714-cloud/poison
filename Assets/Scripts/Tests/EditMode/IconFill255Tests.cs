using System.IO;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [255차 P4-ICON] 전 슬롯 그리드 창 아이콘 = 셀 꽉 참(인셋 0) — 사용자 지시(255차) 계약 핀.
    /// 각 창 인셋 0 소스 핀 + 카운트(배지) 인셋 기존 진실원 유지 핀.
    /// [255차 P4-ICON 후속] iconSize도 각 셀 크기로 갱신(꽉 참 완성) — 인셋 0 유지, 배지 인셋 무변경.
    /// 범위: InventoryWindowUTK · CraftBenchBaseUTK(저장고/벤치) · CookingWindowUTK(입력/결과/스토리지/레시피행).
    /// WarehouseWindowUTK는 IconSize/IconInset 어휘 부재(255차 전수 grep 실측) — 부재 핀으로 고정(파급 없음 보존).
    /// 금지 파일(UTKControls/UTKClickRipple/PressGlow/SleepPanel/EscMenu/Bed/StatusWindowUTK) 미접촉 — API 시그니처 불변, 인자만 변경.
    /// </summary>
    public class IconFill255Tests
    {
        private const string InvPath = "Assets/Scripts/UI/Toolkit/InventoryWindowUTK.cs";
        private const string BenchPath = "Assets/Scripts/UI/Toolkit/CraftBenchBaseUTK.cs";
        private const string CookingPath = "Assets/Scripts/UI/Toolkit/CookingWindowUTK.cs";
        private const string WarehousePath = "Assets/Scripts/UI/Toolkit/WarehouseWindowUTK.cs";

        [Test]
        public void Inventory_IconInset_IsZero_BadgeInsetsRetained()
        {
            string src = File.ReadAllText(InvPath);
            // 인셋 0 — 셀 꽉 참(사용자 지시 255차)
            Assert.That(src, Does.Contain("public const float InvIconInset = 0f;"),
                "[255차 P4-ICON] 가방 아이콘 인셋 0(꽉 참 — 구 21.6 대체).");
            // 배지(카운트) 인셋 유지 — 244차 진실원 무변경
            Assert.That(src, Does.Contain("public const float InvCountRightInset = 7.6f;"), "배지 right 7.6 유지.");
            Assert.That(src, Does.Contain("public const float InvCountBottomInset = 4.6f;"), "배지 bottom 4.6 유지.");
            Assert.That(src, Does.Contain("public const float InvCountBoxHeight = 17f;"), "배지 h17 유지.");
            // 상수 단정(공개 상수)
            Assert.That(ProjectName.UI.Toolkit.InventoryWindowUTK.InvIconInset, Is.EqualTo(0f).Within(0.001f),
                "[255차 P4-ICON] InvIconInset == 0.");
            Assert.That(ProjectName.UI.Toolkit.InventoryWindowUTK.InvIconSize, Is.EqualTo(81.6f).Within(0.001f),
                "[255차 P4-ICON 후속] 아이콘 크기 = 가방 셀 크기 81.6(꽉 참 완성 — 구 38.4 대체).");
        }

        [Test]
        public void CraftBench_StorageAndBench_IconInsetZero_BadgeInsetsRetained()
        {
            string src = File.ReadAllText(BenchPath);
            // 인셋 0 — 저장고/벤치 슬롯 꽉 참(사용자 지시 255차)
            Assert.That(src, Does.Contain("public const float StorageSlotIconInset = 0f;"),
                "[255차 P4-ICON] 저장고 아이콘 인셋 0(구 21.6 대체).");
            Assert.That(src, Does.Contain("public const float BenchSlotIconInset = 0f;"),
                "[255차 P4-ICON] 벤치 재료슬롯 아이콘 인셋 0(구 21.6 대체).");
            // 배지(카운트) 인셋 유지 — 243차 우측정렬 진실원 무변경
            Assert.That(src, Does.Contain("public const float CountRightInset = 7.6f;"), "배지 right 7.6 유지.");
            Assert.That(src, Does.Contain("public const float CountBottomInset = 4.6f;"), "배지 bottom 4.6 유지.");
            Assert.That(src, Does.Contain("public const float CountBoxHeight = 17f;"), "배지 h17 유지.");
            // 상수 단정(공개 상수) — [255차 P4-ICON 후속] iconSize = 각 셀 크기(꽉 참 완성)
            Assert.That(ProjectName.UI.Toolkit.CraftBenchBaseUTK.StorageSlotIconInset, Is.EqualTo(0f).Within(0.001f),
                "[255차 P4-ICON] StorageSlotIconInset == 0.");
            Assert.That(ProjectName.UI.Toolkit.CraftBenchBaseUTK.BenchSlotIconInset, Is.EqualTo(0f).Within(0.001f),
                "[255차 P4-ICON] BenchSlotIconInset == 0.");
            Assert.That(ProjectName.UI.Toolkit.CraftBenchBaseUTK.StorageSlotIconSize, Is.EqualTo(81.6f).Within(0.001f),
                "[255차 P4-ICON 후속] 저장고 아이콘 크기 = StorageCellSize 81.6(꽉 참 완성 — 구 38.4 대체).");
            Assert.That(ProjectName.UI.Toolkit.CraftBenchBaseUTK.BenchSlotIconSize, Is.EqualTo(76.8f).Within(0.001f),
                "[255차 P4-ICON 후속] 벤치 아이콘 크기 = 표준 셀 크기 76.8(꽉 참 완성 — 구 33.6 대체; 실호출은 가변 셀 크기 76.8/60 전달).");
        }

        [Test]
        public void Cooking_AllSlotInsetsZero_BadgeInsetsRetained()
        {
            string src = File.ReadAllText(CookingPath);
            // 인셋 0 — 입력/결과/스토리지/레시피행 전 슬롯 꽉 참(사용자 지시 255차)
            Assert.That(src, Does.Contain("private const float InputSlotIconInset = 0f;"),
                "[255차 P4-ICON] 입력셀 인셋 0(구 21.6 대체).");
            Assert.That(src, Does.Contain("private const float ResultSlotIconInset = 0f;"),
                "[255차 P4-ICON] 결과셀 인셋 0(구 24 대체).");
            Assert.That(src, Does.Contain("private const float StorageCellIconInset = 0f;"),
                "[255차 P4-ICON] 스토리지 셀 인셋 0(구 21.6 대체).");
            Assert.That(src, Does.Contain("private const float RecipeRowCellIconInset = 0f;"),
                "[255차 P4-ICON] 레시피 행 셀 인셋 0(구 14.4 대체).");
            // 구 값 잔존 금지
            Assert.That(src, Does.Not.Contain("InputSlotIconInset = 21.6f"), "구 21.6 잔존 금지(입력셀).");
            Assert.That(src, Does.Not.Contain("ResultSlotIconInset = 24f"), "구 24 잔존 금지(결과셀).");
            Assert.That(src, Does.Not.Contain("StorageCellIconInset = 21.6f"), "구 21.6 잔존 금지(스토리지).");
            Assert.That(src, Does.Not.Contain("RecipeRowCellIconInset = 14.4f"), "구 14.4 잔존 금지(레시피 행).");
            // 배지(카운트) 인셋 유지 — 64:41 Count top 55.2 · 우측 ≈7 무변경
            Assert.That(src, Does.Contain("private const float CountTopInset = 55.2f;"), "배지 top 55.2 유지.");
            Assert.That(src, Does.Contain("private const float CountRightInset = 7f;"), "배지 right 7 유지.");
            // 아이콘 크기 = 각 셀 크기([255차 P4-ICON 후속] 꽉 참 완성 — 입력 76.8/결과 91.2/스토리지 81.6/레시피행 52.8)
            Assert.That(src, Does.Contain("InputSlotIconSize = 76.8f"), "[255차 P4-ICON 후속] 입력셀 아이콘 = 셀 크기 76.8(꽉 참 완성 — 구 33.6 대체).");
            Assert.That(src, Does.Contain("ResultSlotIconSize = 91.2f"), "[255차 P4-ICON 후속] 결과셀 아이콘 = 셀 크기 91.2(꽉 참 완성 — 구 43.2 대체).");
            Assert.That(src, Does.Contain("StorageCellIconSize = 81.6f"), "[255차 P4-ICON 후속] 스토리지 아이콘 = 셀 크기 81.6(꽉 참 완성 — 구 38.4 대체).");
            Assert.That(src, Does.Contain("RecipeRowCellIconSize = 52.8f"), "[255차 P4-ICON 후속] 레시피 행 아이콘 = 셀 크기 52.8(꽉 참 완성 — 구 24 대체).");
        }

        [Test]
        public void Warehouse_HasNoIconInsetVocabulary_ScopeConfirmed()
        {
            // 255차 전수 grep 실측: WarehouseWindowUTK에 IconSize/IconInset 어휘 부재 — 인셋 0 대상 슬롯 호출부 없음.
            // 부재 핀으로 고정 — 향후 어휘 신설 시 본 계약 재심의 트리거.
            string src = File.ReadAllText(WarehousePath);
            Assert.That(src, Does.Not.Contain("IconInset"), "[255차 P4-ICON] 창고 IconInset 어휘 부재(파급 없음).");
            Assert.That(src, Does.Not.Contain("ApplyFigmaSlotGeometry"), "[255차 P4-ICON] 창고 opt-in 지오메트리 미호출.");
        }

        [Test]
        public void UTKSlot_InsetZeroAppliesMarginsZero_CountLabelMarginsZero()
        {
            // API 행위 — 인셋 0 인자 → 호스트 margin 4면 0(꽉 참), 카운트 라벨 margin 4면 0 유지(배지 지오메트리 right/bottom 진실원)
            var slot = new ProjectName.UI.Toolkit.UTKSlot();
            slot.ApplyFigmaSlotGeometry(81.6f, 0f, 7.6f, 4.6f, 17f);
            var icon = slot.IconHost;
            Assert.That(icon.style.marginLeft.value.value, Is.EqualTo(0f).Within(0.001f), "호스트 margin 좌 0.");
            Assert.That(icon.style.marginRight.value.value, Is.EqualTo(0f).Within(0.001f), "호스트 margin 우 0.");
            Assert.That(icon.style.marginTop.value.value, Is.EqualTo(0f).Within(0.001f), "호스트 margin 상 0.");
            Assert.That(icon.style.marginBottom.value.value, Is.EqualTo(0f).Within(0.001f), "호스트 margin 하 0.");
            Assert.That(icon.style.width.value.value, Is.EqualTo(81.6f).Within(0.001f), "호스트 폭 = iconSize 인자(81.6 — 셀 크기 꽉 참).");
            var count = slot.Q<Label>("Count");
            Assert.That(count.style.right.value.value, Is.EqualTo(7.6f).Within(0.001f), "배지 right 7.6 유지.");
            Assert.That(count.style.bottom.value.value, Is.EqualTo(4.6f).Within(0.001f), "배지 bottom 4.6 유지.");
            Assert.That(count.style.marginLeft.value.value, Is.EqualTo(0f).Within(0.001f), "배지 margin 좌 0.");
            Assert.That(count.style.marginTop.value.value, Is.EqualTo(0f).Within(0.001f), "배지 margin 상 0.");
        }
    }
}
