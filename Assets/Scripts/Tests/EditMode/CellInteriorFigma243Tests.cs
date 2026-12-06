using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.UI.Toolkit;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [243차] 셀 내부 Figma 정합 — 창고/전리품/요리/벤치 재료슬롯/상점 + UTKSlot 카운트 우측정렬 API화.
    /// 진실원(Figma, 소수 1자리 raw): 창고 76:7 셀 스트로크 1.2 · 76:41 Count right 7.6/bottom 4.6/h17/fs13.2 fw500 ·
    /// 빈셀 = 프레임+상단 스트립만(WarehouseEmptyMark 부재) / 전리품 70:29 빈셀 스트로크 1.2(상단 스트립 3.6 유지) /
    /// 요리 64:38 입력셀 아이콘 76.8²(셀 꽉 참 — [255차 P4-ICON 후속], 구 33.6 대체)·인셋 0([255차 P4-ICON]) · 64:41 Count top 55.2 · 64:58 결과셀 아이콘 91.2²(셀 꽉 참 — [255차 P4-ICON 후속])·인셋 0([255차 P4-ICON])·카운트 노드 부재 /
    /// 벤치 64:38 재료슬롯 아이콘 76.8²(표준 셀 꽉 참 — [255차 P4-ICON 후속]; 실호출은 가변 셀 크기 76.8/60 전달) · 64:36 카운트 right 7.6/bottom 4.6/h17 / 상점 74:41 Count fw500·박스 h16 /
    /// UTKSlot API 64:36 우측정렬 진실원(기본 파라미터 = 진실치 동일 결과) + countFontMedium 옵션(fw500 → Normal 매핑).
    /// 인벤(InventoryWindowUTK)은 본 차 미접촉 — 건드리지 않음.
    /// </summary>
    public class CellInteriorFigma243Tests
    {
        private const string WarehousePath = "Assets/Scripts/UI/Toolkit/WarehouseWindowUTK.cs";
        private const string LootPath = "Assets/Scripts/UI/Toolkit/LootWindowUTK.cs";
        private const string CookingPath = "Assets/Scripts/UI/Toolkit/CookingWindowUTK.cs";
        private const string BenchPath = "Assets/Scripts/UI/Toolkit/CraftBenchBaseUTK.cs";
        private const string ShopPath = "Assets/Scripts/UI/Toolkit/ShopWindowUTK.cs";
        private const string ControlsPath = "Assets/Scripts/UI/Toolkit/UTKControls.cs";

        [Test]
        public void Warehouse_CellInterior_MatchesFigmaTruth()
        {
            string src = File.ReadAllText(WarehousePath);
            // 셀 스트로크 1.2(×sx/sy 스케일 컨벤션 유지 — Figma 76:7 raw 1.2)
            Assert.That(src, Does.Contain("cell.style.borderBottomWidth = 1.2f * sy"), "셀 스트로크 세로 1.2(76:7).");
            Assert.That(src, Does.Contain("cell.style.borderRightWidth = 1.2f * sx"), "셀 스트로크 가로 1.2(76:7).");
            // Count 우측정렬 진실원(76:41 → 64:36 동형) — raw × 스케일
            Assert.That(src, Does.Contain("count.style.right = 7.6f * sx"), "Count right 7.6.");
            Assert.That(src, Does.Contain("count.style.bottom = 4.6f * sy"), "Count bottom 4.6.");
            Assert.That(src, Does.Contain("count.style.height = 17f * sy"), "Count 박스 h17.");
            Assert.That(src, Does.Contain("count.style.fontSize = 13.2f * sy"), "Count fs13.2.");
            Assert.That(src, Does.Contain("count.style.unityFontStyleAndWeight = FontStyle.Normal"), "Count fw500 → Normal.");
            Assert.That(src, Does.Contain("count.style.minWidth = 16f * sx"), "Count minWidth 16 유지.");
            Assert.That(src, Does.Contain("count.style.unityTextAlign = TextAnchor.MiddleRight"), "Count 우측정렬 유지.");
            // 빈셀 = 프레임+스트립만 — 대시 글리프 생성/조회 코드 완전 부재(소스핀; 주석 기록은 허용)
            Assert.That(src, Does.Not.Contain("name = \"WarehouseEmptyMark\""), "Figma 빈셀 자식 0 — 대시 글리프 생성 코드 부재.");
            Assert.That(src, Does.Not.Contain("cell.Q(\"WarehouseEmptyMark\")"), "대시 글리프 조회/표시 코드 부재.");
            // 아이콘 38.4/21.6 무변경(창고 진실치)
            Assert.That(src, Does.Contain("iconWidth = 38.4f * sx"), "창고 아이콘 38.4 진실치 무변경.");
            Assert.That(src, Does.Contain("iconOffsetX = 21.6f * sx"), "창고 아이콘 인셋 21.6 무변경.");
        }

        [Test]
        public void Loot_EmptyCell_StrokeIsFigma1_2()
        {
            string src = File.ReadAllText(LootPath);
            // 빈셀 좌/우/하 스트로크 1→1.2(70:29), 상단 스트립 3.6 유지(70:56)
            Assert.That(src, Does.Contain("slot.style.borderRightWidth = 1.2f"), "빈셀 스트로크 1.2(70:29).");
            Assert.That(src, Does.Contain("slot.style.borderTopWidth = 3.6f"), "상단 스트립 3.6 유지(70:56).");
            Assert.That(src, Does.Not.Contain(
                "slot.style.borderBottomWidth = slot.style.borderLeftWidth = slot.style.borderRightWidth = 1f;"),
                "빈셀 구 1px 잔존 금지(점유셀 ApplyDarkSlotStyle 1px는 본 차 무변경 — 별도 플래그).");
        }

        [Test]
        public void Cooking_CellInterior_MatchesFigmaTruth()
        {
            string src = File.ReadAllText(CookingPath);
            // 진실원 상수화(64:36/64:38/64:41/64:58)
            Assert.That(src, Does.Contain("InputSlotIconSize = 76.8f"), "[255차 P4-ICON 후속] 입력셀 아이콘 = 셀 크기 76.8(꽉 참 완성 — 구 33.6 대체).");
            Assert.That(src, Does.Contain("InputSlotIconInset = 0f"), "[255차 P4-ICON] 입력셀 아이콘 인셋 0(구 21.6 대체).");
            Assert.That(src, Does.Contain("CountTopInset = 55.2f"), "Count top 55.2(64:41).");
            Assert.That(src, Does.Contain("ResultSlotIconSize = 91.2f"), "[255차 P4-ICON 후속] 결과셀 아이콘 = 셀 크기 91.2(꽉 참 완성 — 구 43.2 대체).");
            Assert.That(src, Does.Contain("ResultSlotIconInset = 0f"), "[255차 P4-ICON] 결과셀 아이콘 인셋 0(구 24 대체).");
            // 입력셀 3개 — opt-in 지오메트리 호출(현 100% 호스트 불일치 수리)
            Assert.That(src, Does.Contain("cell.ApplyFigmaSlotGeometry(InputSlotIconSize, InputSlotIconInset)"),
                "입력셀 지오메트리 opt-in 호출.");
            // 결과셀 — 91.2/0 지오메트리([255차 P4-ICON 후속] 셀 꽉 참) + 카운트 미표시(64:58에 카운트 노드 부재)
            Assert.That(src, Does.Contain("_resultCell.ApplyFigmaSlotGeometry(ResultSlotIconSize, ResultSlotIconInset)"),
                "결과셀 지오메트리 opt-in 호출.");
            Assert.That(src, Does.Not.Contain("_resultCell.SetCount(1)"), "결과셀 카운트 미표시(64:58 노드 부재 — Figma 정합 우선).");
        }

        [Test]
        public void Bench_IngredientSlot_MatchesFigmaTruth()
        {
            // 진실원 상수 단정
            Assert.That(CraftBenchBaseUTK.BenchSlotIconSize, Is.EqualTo(76.8f).Within(0.001f), "[255차 P4-ICON 후속] 재료슬롯 아이콘 = 표준 셀 크기 76.8(꽉 참 완성 — 구 33.6 대체; 실호출은 가변 셀 크기 76.8/60 전달).");
            Assert.That(CraftBenchBaseUTK.BenchSlotIconInset, Is.EqualTo(0f).Within(0.001f), "[255차 P4-ICON] 재료슬롯 아이콘 인셋 0(구 21.6 대체).");
            Assert.That(CraftBenchBaseUTK.CountRightInset, Is.EqualTo(7.6f).Within(0.001f), "카운트 right 7.6(64:36).");
            Assert.That(CraftBenchBaseUTK.CountBottomInset, Is.EqualTo(4.6f).Within(0.001f), "카운트 bottom 4.6(64:36).");
            Assert.That(CraftBenchBaseUTK.CountBoxHeight, Is.EqualTo(17f).Within(0.001f), "카운트 박스 h17(64:36).");
            // [255차 P4-ICON] 구 인셋 합동 핀(21.6+33.6+21.6=76.8) 철회 — 인셋 0 꽉 참 계약으로 대체(사용자 지시 255차).
            // [255차 P4-ICON 후속] iconSize도 셀 크기로 갱신(33.6→표준 76.8, 실호출은 가변 셀 크기 ingredientSlotSize 전달) — 꽉 참 완성.
            // 76.8셀 카운트 top 등가 55.2(64:41) — bottom 4.6 + h 17 산술 검증
            Assert.That(76.8f - CraftBenchBaseUTK.CountBoxHeight - CraftBenchBaseUTK.CountBottomInset,
                Is.EqualTo(55.2f).Within(0.001f), "벤치 카운트 top 등가 55.2(64:41).");
            // 호출부 원문 핀 — 재료 슬롯 루프에서 가변 셀 크기(=각 셀 크기) 인자 사용([255차 P4-ICON 후속])
            string src = File.ReadAllText(BenchPath);
            Assert.That(src, Does.Contain("slot.ApplyFigmaSlotGeometry(ingredientSlotSize, BenchSlotIconInset, CountRightInset, CountBottomInset)"),
                "재료 슬롯 opt-in 지오메트리 호출(iconSize = 가변 셀 크기 76.8/60 — [255차 P4-ICON 후속] 꽉 참).");
        }

        [Test]
        public void Shop_CountCell_Fw500AndHeight16Pinned()
        {
            string src = File.ReadAllText(ShopPath);
            // 진실원 상수화(74:41)
            Assert.That(ShopWindowUTK.StoreCellCountRight, Is.EqualTo(6.4f).Within(0.001f), "카운트 우측 여백 6.4(74:41).");
            Assert.That(ShopWindowUTK.StoreCellCountTop, Is.EqualTo(44.4f).Within(0.001f), "카운트 top 44.4(74:41).");
            Assert.That(ShopWindowUTK.StoreCellCountFontSize, Is.EqualTo(12f).Within(0.001f), "카운트 fs12.");
            Assert.That(ShopWindowUTK.StoreCellCountHeight, Is.EqualTo(16f).Within(0.001f), "카운트 박스 h16(74:41).");
            // [243차] 불일치 2건 수리 원문 핀 — fw500 명시 + height 16 핀
            Assert.That(src, Does.Contain("countLabel.style.unityFontStyleAndWeight = FontStyle.Normal"), "fw500 → Normal 명시.");
            Assert.That(src, Does.Contain("countLabel.style.height = StoreCellCountHeight"), "카운트 박스 h16 핀.");
            // 대조 일치 목록(131차 이력) — 회귀 방지 핀
            Assert.That(src, Does.Contain("countLabel.style.right = StoreCellCountRight"), "우측 여백 6.4 유지.");
            Assert.That(src, Does.Contain("countLabel.style.top = StoreCellCountTop"), "top 44.4 유지.");
            Assert.That(src, Does.Contain("countLabel.style.color = UTKTheme.TextSub"), "#8B949E 유지.");
        }

        [Test]
        public void UTKSlot_CountRightAlign_ApiDefaultsMatchFigmaTruth()
        {
            // 기본 파라미터(무인자) = 우측정렬 진실치와 동일 결과(64:36)
            var slot = new UTKSlot();
            slot.ApplyFigmaSlotGeometry();
            var count = slot.Q<Label>("Count");
            Assert.That(count.style.position.value, Is.EqualTo(Position.Absolute), "카운트 absolute.");
            Assert.That(count.style.left.keyword, Is.EqualTo(StyleKeyword.Auto), "left Auto 상쇄(멱등).");
            Assert.That(count.style.top.keyword, Is.EqualTo(StyleKeyword.Auto), "top Auto 상쇄(멱등).");
            Assert.That(count.style.right.value.value, Is.EqualTo(7.6f).Within(0.001f), "right 7.6(64:36).");
            Assert.That(count.style.bottom.value.value, Is.EqualTo(4.6f).Within(0.001f), "bottom 4.6(64:36).");
            Assert.That(count.style.height.value.value, Is.EqualTo(17f).Within(0.001f), "h 17.");
            Assert.That(count.style.unityTextAlign.value, Is.EqualTo(TextAnchor.MiddleRight), "MiddleRight.");
            Assert.That(count.style.marginLeft.value.value, Is.EqualTo(0f).Within(0.001f), "마진 4면 0.");
            Assert.That(count.style.marginTop.value.value, Is.EqualTo(0f).Within(0.001f), "마진 상 0.");
        }

        [Test]
        public void UTKSlot_CountFontMedium_OptionMapsToFw500Normal()
        {
            // countFontMedium=true → FontStyle.Normal(Figma fw500 매핑 규약) / false(기본) → 서체 미개입(SetCount 계약 유지)
            var withMedium = new UTKSlot();
            withMedium.ApplyFigmaSlotGeometry(countFontMedium: true);
            Assert.That(withMedium.Q<Label>("Count").style.unityFontStyleAndWeight.value, Is.EqualTo(FontStyle.Normal),
                "countFontMedium=true → Normal(fw500).");

            var withoutMedium = new UTKSlot();
            withoutMedium.ApplyFigmaSlotGeometry();
            Assert.That(withoutMedium.Q<Label>("Count").style.unityFontStyleAndWeight.keyword, Is.EqualTo(StyleKeyword.Null),
                "countFontMedium=false(기본) → 서체 미개입(USS/계약 유지).");
        }

        [Test]
        public void UTKSlot_CountRightAlign_IsIdempotent()
        {
            // 멱등 — 반복 호출(구 left/top 잔존 상황 포함)에도 진실치 불변
            var slot = new UTKSlot();
            slot.ApplyFigmaSlotGeometry(38.4f, 21.6f, 57.6f, 60f);   // 구 좌표 진실치로 1회 호출(과거 API 흔적 시뮬레이션)
            slot.ApplyFigmaSlotGeometry(38.4f, 21.6f);              // 2회 호출 — 기본 진실치
            var count = slot.Q<Label>("Count");
            Assert.That(count.style.left.keyword, Is.EqualTo(StyleKeyword.Auto), "구 left 잔존 상쇄(멱등).");
            Assert.That(count.style.right.value.value, Is.EqualTo(7.6f).Within(0.001f), "반복 호출 후에도 right 7.6.");
            Assert.That(count.style.bottom.value.value, Is.EqualTo(4.6f).Within(0.001f), "반복 호출 후에도 bottom 4.6.");
        }
    }
}
