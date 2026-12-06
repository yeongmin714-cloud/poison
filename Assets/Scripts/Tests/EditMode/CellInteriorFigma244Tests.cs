using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.UI.Toolkit;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [244차] 셀 내부 Figma 정합 확장 — 인벤 가방 셀 + 요리 레시피 행 슬롯.
    /// 진실원(2026-12-02 재실측, 사용자 승인 "인벤뿐 아니라 모두 Figma 기준 정합"):
    ///  · 인벤 가방 15:4 — 아이콘 81.6²(셀 꽉 참 완성 — [255차 P4-ICON 후속], 구 38.4 대체)@인셋 0([255차 P4-ICON], 구 21.6 대체) + 카운트 우측정렬 right 7.6/bottom 4.6/h 17/fs 13.2 fw500(Normal 매핑) #8B949E.
    ///    185차 꽉 채움(4px 인셋)·가독성 조정(fs15.6·bottom 3.2·h20) 철회 — 단, Figma 표준 자체가 가독성 보유(fs13.2)라 렌더 손실 없음.
    ///  · 요리 레시피 행 64:72 — 52.8² 셀 프레임(r9.6 · fill #21262D@0.6 · stroke #30363D@0.5 1.2) + dish 실데이터 아이콘 52.8²(셀 꽉 참 완성 — [255차 P4-ICON 후속], 구 24 대체)@인셋 0([255차 P4-ICON]).
    ///    52.8 셀 크기·gap 12·상단 티어 스트립은 무변경. 카운트 노드는 64:72에 없음(명시 숨김).
    ///  · 장비 경로(EquipGrid) 무변경 — 144차에 이미 Figma 일치(아이콘 21.6/38.4 absolute 블록 유지 단정).
    /// </summary>
    public class CellInteriorFigma244Tests
    {
        private const string InvPath = "Assets/Scripts/UI/Toolkit/InventoryWindowUTK.cs";
        private const string CookingPath = "Assets/Scripts/UI/Toolkit/CookingWindowUTK.cs";

        [Test]
        public void Inventory_BagCell_InteriorMatchesFigmaTruth()
        {
            string src = File.ReadAllText(InvPath);
            // opt-in API 호출 핀 — 가방 셀(호출부는 BuildSlotCell 1곳뿐, 장비는 ApplyEquipCardBase 별도 경로)
            Assert.That(src, Does.Contain(
                    "slot.ApplyFigmaSlotGeometry(InvIconSize, InvIconInset, InvCountRightInset, InvCountBottomInset, InvCountBoxHeight, countFontMedium: true)"),
                "가방 셀 내부 지오메트리 opt-in API(242/243 창 패턴 일원화).");
            // 진실원 상수화(242/243 창 패턴)
            // [255차 P4-ICON 후속2] 진실원 상수 갱신 — InvIconSize 81.6(구 38.4 대체)
            Assert.That(InventoryWindowUTK.InvIconSize, Is.EqualTo(81.6f).Within(0.001f), "가방 아이콘 81.6²(구 38.4 대체).");
            Assert.That(InventoryWindowUTK.InvIconInset, Is.EqualTo(0f).Within(0.001f), "[255차 P4-ICON] 가방 아이콘 인셋 0(구 21.6 대체).");
            Assert.That(InventoryWindowUTK.InvCountRightInset, Is.EqualTo(7.6f).Within(0.001f), "카운트 right 7.6.");
            Assert.That(InventoryWindowUTK.InvCountBottomInset, Is.EqualTo(4.6f).Within(0.001f), "카운트 bottom 4.6.");
            Assert.That(InventoryWindowUTK.InvCountBoxHeight, Is.EqualTo(17f).Within(0.001f), "카운트 박스 h17.");
            Assert.That(InventoryWindowUTK.InvCountFontSize, Is.EqualTo(13.2f).Within(0.001f), "카운트 fs13.2.");
            // [255차 P4-ICON] 구 인셋 합동 핀(21.6+38.4+21.6=81.6) 철회 — 인셋 0 꽉 참 계약으로 대체(사용자 지시 255차)
            // 81.6셀 카운트 top 등가 60 — bottom 4.6 + h 17 산술 검증
            Assert.That(81.6f - InventoryWindowUTK.InvCountBoxHeight - InventoryWindowUTK.InvCountBottomInset,
                Is.EqualTo(60f).Within(0.001f), "카운트 top 등가 60(하단 진실원 산술).");
            // 185차 철회 원문 부재 — "꽉 채움" 수리 흔적(absolute 4px 인셋 블록)·가독성 조정 수치 금지
            Assert.That(src, Does.Not.Contain("[아이콘 꽉 채움 수리]"), "185차 꽉 채움 수리 철회 — 주석/블록 부재.");
            Assert.That(src, Does.Not.Contain("const float iconInset = 4f;"), "185차 4px 인셋 상수 부재(38.4@21.6 대체).");
            Assert.That(src, Does.Not.Contain("countLabel.style.fontSize = 15.6f;"), "185차 fs15.6 철회(13.2).");
            Assert.That(src, Does.Not.Contain("countLabel.style.bottom = 3.2f;"), "185차 bottom 3.2 철회(4.6).");
            Assert.That(src, Does.Not.Contain("countLabel.style.height = 20f;"), "185차 h20 철회(17).");
            // API 미개입 항목(fs/색) 본 창 명시 핀
            Assert.That(src, Does.Contain("countLabel.style.fontSize = InvCountFontSize;"), "fs13.2 명시 핀.");
            Assert.That(src, Does.Contain("countLabel.style.color = new StyleColor(UTKTheme.TextSub);"), "#8B949E 유지.");
            // 장비 경로 무변경 — EquipCard 쪽 아이콘 21.6/38.4 absolute 블록 유지(144차 Figma 일치)
            Assert.That(src, Does.Contain("iconHost.style.left = 21.6f;"), "장비 카드 아이콘 21.6 무변경.");
            Assert.That(src, Does.Contain("iconHost.style.width = 38.4f;"), "장비 카드 아이콘 38.4 무변경.");
        }

        [Test]
        public void UTKSlot_BagCellGeometry_ApiAppliedWithInvTruth()
        {
            // API 동작 핀 — 인벤 진실치 인자로 호출 시 아이콘 호스트/카운트 실측(EditMode 스타일 계약)
            var slot = new UTKSlot();
            slot.ApplyFigmaSlotGeometry(InventoryWindowUTK.InvIconSize, InventoryWindowUTK.InvIconInset,
                InventoryWindowUTK.InvCountRightInset, InventoryWindowUTK.InvCountBottomInset,
                InventoryWindowUTK.InvCountBoxHeight, countFontMedium: true);
            var icon = slot.Q<VisualElement>("Icon");
            // [255차 P4-ICON 후속2] 아이콘 호스트 실측 핀 갱신 — 81.6(구 38.4 대체)
            Assert.That(icon.style.width.value.value, Is.EqualTo(81.6f).Within(0.001f), "아이콘 호스트 81.6²(구 38.4 대체).");
            Assert.That(icon.style.height.value.value, Is.EqualTo(81.6f).Within(0.001f), "아이콘 호스트 높이 81.6(구 38.4 대체).");
            Assert.That(icon.style.marginLeft.value.value, Is.EqualTo(0f).Within(0.001f), "[255차 P4-ICON] 아이콘 인셋 0(좌).");
            Assert.That(icon.style.marginTop.value.value, Is.EqualTo(0f).Within(0.001f), "[255차 P4-ICON] 아이콘 인셋 0(상).");
            var count = slot.Q<Label>("Count");
            Assert.That(count.style.position.value, Is.EqualTo(Position.Absolute), "카운트 absolute(우측정렬).");
            Assert.That(count.style.right.value.value, Is.EqualTo(7.6f).Within(0.001f), "카운트 right 7.6.");
            Assert.That(count.style.bottom.value.value, Is.EqualTo(4.6f).Within(0.001f), "카운트 bottom 4.6.");
            Assert.That(count.style.height.value.value, Is.EqualTo(17f).Within(0.001f), "카운트 h17.");
            Assert.That(count.style.unityTextAlign.value, Is.EqualTo(TextAnchor.MiddleRight), "카운트 MiddleRight.");
            Assert.That(count.style.unityFontStyleAndWeight.value, Is.EqualTo(FontStyle.Normal), "fw500 → Normal 매핑.");
        }

        [Test]
        public void Cooking_RecipeRowSlot_MatchesFigmaTruth()
        {
            string src = File.ReadAllText(CookingPath);
            // 52.8 셀·gap 12·티어 스트립 — 무변경 핀
            Assert.That(src, Does.Contain("rowCell.style.width = 52.8f;"), "레시피 행 셀 52.8 무변경(64:72).");
            Assert.That(src, Does.Contain("rowCell.style.marginRight = 12f;"), "gap 12 무변경(64:71).");
            Assert.That(src, Does.Contain("rowCell.SetTierStrip(true, TierColorFor((int)dish.rarity));"), "상단 티어 스트립 무변경.");
            // [244차] 신설 — 셀 프레임(144차 공용 어휘: ApplyElementBorder/ApplyRadius) + fill
            Assert.That(src, Does.Contain("rowCell.style.backgroundColor = new StyleColor(RecipeRowCellFill);"), "셀 fill #21262D@0.6.");
            Assert.That(src, Does.Contain("UTKTheme.ApplyElementBorder(rowCell);"), "셀 프레임 스트로크 #30363D@0.5 1.2.");
            Assert.That(src, Does.Contain("UTKTheme.ApplyRadius(rowCell, 9.6f);"), "셀 프레임 r9.6.");
            // [244차] 신설 — dish 실데이터 아이콘(본 창 _resultCell 선례와 동일 경로)
            Assert.That(src, Does.Contain("rowCell.SetIcon(ItemIconDatabase.GetOrCreateIcon(dish));"), "행 아이콘 — 실데이터(dish) SetIcon.");
            // [255차 P4-ICON 후속2] 신설 갱신 — 64:72 아이콘 52.8²@인셋 0 지오메트리 opt-in(구 24 대체)
            Assert.That(src, Does.Contain("rowCell.ApplyFigmaSlotGeometry(RecipeRowCellIconSize, RecipeRowCellIconInset);"),
                "행 슬롯 지오메트리 opt-in 호출(52.8@0 — [255차 P4-ICON 후속] 꽉 참).");
            Assert.That(src, Does.Contain("RecipeRowCellIconSize = 52.8f"), "[255차 P4-ICON 후속2] 64:72 아이콘 52.8² 상수(구 24 대체).");
            Assert.That(src, Does.Contain("RecipeRowCellIconInset = 0f"), "[255차 P4-ICON] 64:72 아이콘 인셋 0 상수(구 14.4 대체).");
            // [255차 P4-ICON] 구 인셋 합동 핀(14.4+24+14.4=52.8) 철회 — 인셋 0 꽉 참 계약으로 대체(사용자 지시 255차)
            // 카운트 노드 부재 — 명시 숨김(빈 텍스트 + display None)
            Assert.That(src, Does.Contain("rowCell.SetCount(0);"), "64:72 카운트 노드 부재 — 명시 숨김.");
        }
    }
}
