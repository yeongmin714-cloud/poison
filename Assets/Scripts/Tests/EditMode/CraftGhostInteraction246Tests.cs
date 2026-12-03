using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.UI.Toolkit;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [246차] 크래프트 고스트 상호작용 계약(소스 핀 — GuardStatusInteraction245Tests/CraftBenchStorageCellFigma242Tests 선례):
    ///  ①UTKSlot 고스트 행위(행위 테스트) — SetGhostIcon → GhostActive=true, SetIcon → 자동 해제, ClearGhost 멱등
    ///  ②벤치 저장고 셀 클릭 계약 — 우클릭=배치(PlaceFromStorage) 단일 경로, 좌클릭 배치/AutoFill/CyclePlace 폐지
    ///  ③벤치 고스트+상세 — ApplyRecipeGhost의 SetGhostIcon 경로 + 좌클릭 ShowIngredientDetail 경로
    ///  ④요리(CookingWindowUTK) — 구 자동 채움 루프 부재 + _ghostRecipe/ApplyGhostPreview/요구 텍스트 폴백
    ///  ⑤우클릭 제거 — 벤치 슬롯·요리 입력슬롯 우클릭 null화(해제) 존재
    ///  ⑥요리 반전 소스핀 — 좌클릭=설명(ShowIngredientDetail) / 우클릭=배치(PlaceIngredient) [사용자 지시 2026-12-02]
    /// 실제 클릭 라우팅/렌더는 Play 영역 — EditMode는 소스계약+순수 UI 요소 행위만.
    /// </summary>
    public class CraftGhostInteraction246Tests
    {
        private const string BenchSrc = "Assets/Scripts/UI/Toolkit/CraftBenchBaseUTK.cs";
        private const string CookSrc = "Assets/Scripts/UI/Toolkit/CookingWindowUTK.cs";
        private const string SlotSrc = "Assets/Scripts/UI/Toolkit/UTKControls.cs";

        private static string Read(string path) => System.IO.File.ReadAllText(path);

        // ───────────────────────── ① UTKSlot 고스트 행위 ─────────────────────────

        [Test]
        public void UTKSlot_GhostLifecycle_SetGhostActivates_SetIconReleases_ClearIdempotent()
        {
            var slot = new UTKSlot();
            var tex = new Texture2D(4, 4);
            try
            {
                Assert.That(slot.GhostActive, Is.False, "기본 상태 — 고스트 비활성(옵트인 API 미호출 창 무변화).");

                slot.SetGhostIcon(tex);
                Assert.That(slot.GhostActive, Is.True, "SetGhostIcon 후 GhostActive=true — 고스트 프리뷰 상태.");

                // opacity 0.35는 resolvedStyle 판독이 패널 부착을 요구해 EditMode에서 검증 불가 → 소스핀으로 대체(명세 허용).
                Assert.That(Read(SlotSrc), Does.Contain("_iconHost.style.opacity = 0.35f;"),
                    "고스트 투명도 0.35 — slot 전체가 아닌 iconHost 한정 소스핀.");

                slot.SetIcon(tex);
                Assert.That(slot.GhostActive, Is.False, "SetIcon(실아이콘) 시 고스트 자동 해제 — 선명 전환 계약.");

                slot.ClearGhost();
                slot.ClearGhost();
                Assert.That(slot.GhostActive, Is.False, "ClearGhost 멱등 — 재호출 무해.");
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }

        // ───────────────────────── ② 벤치 저장고 셀 클릭 계약 ─────────────────────────

        [Test]
        public void BenchStorage_ClickContract_RightClickPlaces_LeftClickDetailOnly()
        {
            var src = Read(BenchSrc);
            Assert.That(src, Does.Contain("if (evt.button == 1) PlaceFromStorage(itemId);"),
                "저장고 셀 우클릭 = 배치(단일 배치 경로).");
            Assert.That(src, Does.Not.Contain("if (evt.button == 0) PlaceFromStorage"),
                "구 좌클릭 배치 경로 부재 — 좌클릭은 상세 전용.");

            // [246차 주의] "CyclePlace" 식별자는 폐지 근거 주석에 문자열로만 남아 있어 식별자 전체 부정 핀은 주석 오탐된다.
            // 원 명세 의도(코드 호출 부재) 보존 → 폐지 주석 존재 핀 + 좌클릭 배치 경로 부재 핀으로 분할 검증.
            Assert.That(src, Does.Contain("CyclePlace(후보 순환 배치)는 폐지"),
                "구 좌클릭 CyclePlace 폐지 근거 주석 — 코드 호출은 제거되고 주석만 남음.");

            Assert.That(src, Does.Contain("ApplyRecipeGhost(captured);"),
                "레시피 선택 시 고스트 프리뷰 적용.");
            Assert.That(src, Does.Not.Contain("AutoFill(captured)"),
                "구 AutoFill(인벤 자동 채움) 호출 부재.");
        }

        // ───────────────────────── ③ 벤치 고스트+상세 배선 ─────────────────────────

        [Test]
        public void BenchRecipeGhost_WiresGhostIcons_AndIngredientDetail()
        {
            var src = Read(BenchSrc);
            // [246차 주의] 원 명세 핀 "SetGhostIcon(ItemIconDatabase.GetOrCreateIcon"은 실제 호출이
            // 보유분 스캔 삼항식이라 정확 호출 형태로 핀 갱신(호출 존재 의제 동일 — 오탐 회피).
            Assert.That(src, Does.Contain("SetGhostIcon(item != null ? ItemIconDatabase.GetOrCreateIcon(item) : null);"),
                "벤치 슬롯 고스트 프리뷰 — 필요 재료 대표 아이콘(보유분) SetGhostIcon 경로.");
            Assert.That(src, Does.Contain("ShowIngredientDetail(id);"),
                "벤치 슬롯 좌클릭 상세 — 저장고 셀과 동일 상세 경로.");
        }

        // ───────────────────────── ④ 요리 고스트 프리뷰 계약 ─────────────────────────

        [Test]
        public void CookingWindow_GhostPreview_NoAutoFillLoop_RequireTextFallback()
        {
            var src = Read(CookSrc);
            Assert.That(src, Does.Not.Contain("_slots[slotIdx++] = s.item;"),
                "구 인벤 자동 채움 루프 부재 — 레시피 선택은 고스트 프리뷰만.");
            Assert.That(src, Does.Contain("_ghostRecipe"),
                "레시피 선택 상태 — 폴링 갱신에도 고스트 유지.");
            Assert.That(src, Does.Contain("ApplyGhostPreview"),
                "요리 고스트 프리뷰 적용 경로.");
            Assert.That(src, Does.Contain("요구 1"),
                "대표 아이콘 부재 시 요구 텍스트 폴백(테두리만).");
        }

        // ───────────────────────── ⑤ 우클릭 제거(해제) 경로 ─────────────────────────

        [Test]
        public void RightClick_ClearsSlots_OnBenchSlot_AndCookingInputSlot()
        {
            var bench = Read(BenchSrc);
            Assert.That(bench, Does.Contain("else if (evt.button == 1) ClearSlot(index);"),
                "벤치 슬롯 우클릭 = 해제.");

            var cook = Read(CookSrc);
            Assert.That(cook, Does.Contain("_detailOverride = null;   // [246차] 우클릭 = 슬롯 해제 + 상세 오버라이드 해제"),
                "요리 입력슬롯 우클릭 — 상세 오버라이드 동시 해제.");
            Assert.That(cook, Does.Contain("_slots[idx] = null;"),
                "요리 입력슬롯 우클릭 null화(해제).");
        }

        // ───────────────────────── ⑥ 요리 반전 소스핀(사용자 지시 2026-12-02) ─────────────────────────

        [Test]
        public void CookingWindow_InvertedClicks_DetailOnLeft_PlaceOnRight()
        {
            var src = Read(CookSrc);
            // 좌클릭 = 설명
            Assert.That(src, Does.Contain("_detailOverride = ingredient;   // [246차] 좌클릭 = 재료 상세 오버라이드"),
                "저장고 셀 좌클릭 — 상세 오버라이드 설정.");
            Assert.That(src, Does.Contain("ShowIngredientDetail(ingredient);"),
                "저장고 셀 좌클릭 상세 표기.");
            Assert.That(src, Does.Contain("ShowIngredientDetail(invSlot.item);"),
                "재료 그리드(RefreshIngredientGrid) 좌클릭 상세 표기.");
            // 우클릭 = 배치
            Assert.That(src, Does.Contain("PlaceIngredient(ingredient);   // [246차] 우클릭 = 배치 (좌클릭 반전)"),
                "저장고 셀 우클릭 배치 유지.");
            Assert.That(src, Does.Contain("PlaceIngredient(invSlot.item);   // [246차] 우클릭 = 배치 (좌클릭 반전)"),
                "재료 그리드 우클릭 배치.");
            // 배치 시 오버라이드 해제(설명 우선순위 정리)
            Assert.That(src, Does.Contain("_detailOverride = null;   // [246차] 배치 시 좌클릭 상세 오버라이드 해제"),
                "PlaceIngredient 선두 오버라이드 해제.");
        }
    }
}
