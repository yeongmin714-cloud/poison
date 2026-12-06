using System.IO;
using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [255차 P1-CONST — ConstructionWindowUTK ↔ Figma 239:683 diff 배선 계약]
    ///
    /// 진실원: docs/figma_gap_255/truth-values.md §3 (239:683 "전초기지 건설 관리" 1600×1040).
    /// 255차 Phase1-B diff 대조 결과 ①~④ 전 요소가 기존 차수(105차 C / 125차 후속37 / 144차 P7-CON) 배선으로
    /// truth §3와 정합 — 수정 0 판정. 본 테스트는 그 배선을 소스핀+수치 핀으로 고정하는 회귀 방지선.
    ///
    ///  ① 보유 재료 요약 432×110 — "공용 창고"(#8B949E) + "건설 전 보유량"(#586473) + 재료 잔고 칩 81.6×70×5 fill #0F141B
    ///  ② 건설 재료 관리 — 열 제목 920×32 fill #0F141B + 필요 재료 행 920×64, 부족 행 fill #E5AD65@0.063 강조 + "공용 창고 기준 · 수량 단위: 개"(#8B949E)
    ///  ③ 건설 실행 영역 920×106 fill #E5AD65@0.063 — 건설 불가 사유(우단 532 = 16+516) + 재료 획득처 보기 108×42 fill #58A6FF@0.078(클릭 → 기존 UTKToastService 토스트 — 신규 시스템 금지) + 건설하기 224×42(비활성 #252D38) + 조건 확인 "✓ 부지 확보 ✓ 작업 인원"(#8B949E) / "! 재료 N종 부족"(#E5AD65)
    ///  ④ 시설 목록 432×565 — 항목 420×101(선택 #1A2839 / 일반 #191F27) + scrollbar track 4×537 #20262E / thumb 4×208 #58A6FF
    ///
    /// 기존 기능 무손상: 배치 흐름 계약(GetPlacePosition → ResolveTerritoryAt → TryPlace → 토스트)·필터 탭(전체/건설 가능/재료 부족/기타) 유지.
    ///
    /// 실행 판정은 QA 서브에이전트 증거로 확정(구현 서브에이전트는 실행하지 않음).
    /// </summary>
    public sealed class ConstructionFigma239Wire255Tests
    {
        private const string SourcePath = "Assets/Scripts/UI/Toolkit/ConstructionWindowUTK.cs";

        private static string WindowSrc() => File.ReadAllText(SourcePath);

        // ═══════════════ ① 보유 재료 요약 432×110 ═══════════════

        [Test]
        public void Wire255_MaterialSummary_BoxGeometryAndLabels()
        {
            string src = WindowSrc();

            Assert.That(src, Does.Contain("[255차 P1-CONST"), "[255차] 마커 주석.");
            Assert.That(src, Does.Contain("SummaryBoxW = 432f, SummaryBoxH = 110f"),
                "① 보유 재료 요약 432×110 — truth §3.");
            Assert.That(src, Does.Contain("SummaryCellW = 81.6f, SummaryCellH = 70f"),
                "① 재료 잔고 칩 81.6×70.");
            Assert.That(src, Does.Contain("MakeLabel(\"공용 창고\", 11f, 700, TextSub"),
                "① '공용 창고' 헤더 #8B949E(TextSub).");
            Assert.That(src, Does.Contain("MakeLabel(\"건설 전 보유량\", 10f, 400, TextDim"),
                "① '건설 전 보유량' #586473(TextDim).");
            Assert.That(src, Does.Contain("name = \"SummaryCell_\" + SummaryMaterials[i].itemId"),
                "① 재료 잔고 칩 ×5 — SummaryMaterials 루프 셀.");
        }

        [Test]
        public void Wire255_MaterialSummary_CellFill_DarkSurface()
        {
            string src = WindowSrc();

            Assert.That(src, Does.Contain("0x0F, 0x14, 0x1B"), "① 칩 fill #0F141B 토큰.");
            // 요약 셀 루프 본문에 InputCol fill 배선(1202~1208행 — 셀 name → backgroundColor 순서 핀)
            int cellIdx = src.IndexOf("name = \"SummaryCell_\" + SummaryMaterials[i].itemId");
            int fillIdx = src.IndexOf("cell.style.backgroundColor = new StyleColor(InputCol);", cellIdx);
            Assert.That(fillIdx, Is.GreaterThan(cellIdx), "① SummaryCell 루프가 InputCol(#0F141B) fill 배선.");
        }

        // ═══════════════ ② 건설 재료 관리 920×322 ═══════════════

        [Test]
        public void Wire255_MaterialTable_HeaderAndRows()
        {
            string src = WindowSrc();

            Assert.That(src, Does.Contain("MatColHeaderH = 32f"), "② 열 제목 920×32.");
            Assert.That(src, Does.Contain("MaterialRowH = 64f"), "② 필요 재료 행 920×64.");
            Assert.That(src, Does.Contain("colHeader.style.backgroundColor = new StyleColor(InputCol);"),
                "② 열 제목 fill #0F141B.");
            Assert.That(src, Does.Contain("공용 창고 기준 · 수량 단위: 개"),
                "② '공용 창고 기준 · 수량 단위: 개' 기준 문구.");
        }

        [Test]
        public void Wire255_MaterialTable_ShortageRow_WarnHighlight()
        {
            string src = WindowSrc();

            Assert.That(src, Does.Contain("sufficient ? SurfaceCol : WarnBg"),
                "② 부족 행 fill #E5AD65@0.063(WarnBg) 강조 — 충분 행 #191F27(SurfaceCol) 분기.");
            Assert.That(src, Does.Contain("WarnAlpha = 0.063f"), "② 경고 배경 알파 0.063 진실치.");
            // 부족 행 stroke 0.22 보강 배선
            Assert.That(src, Does.Contain("WarnStrokeAlpha = 0.22f"), "② 부족 행/박스 stroke 0.22.");
        }

        // ═══════════════ ③ 건설 실행 영역 920×106 ═══════════════

        [Test]
        public void Wire255_ExecuteBox_GeometryAndWarnFill()
        {
            string src = WindowSrc();

            Assert.That(src, Does.Contain("ExecuteW = 920f, ExecuteH = 106f"), "③ 건설 실행 920×106.");
            Assert.That(src, Does.Contain("_executeBox.style.backgroundColor = new StyleColor(WarnBg);"),
                "③ 부족 상태 실행 박스 fill #E5AD65@0.063 — truth §3 목업 상태.");
            Assert.That(src, Does.Contain("\"ShortageReason\""),
                "③ 건설 불가 사유 라벨(우단 532 = 16+516 — [105차 C] 영역 정합).");
        }

        [Test]
        public void Wire255_SourceButton_ExistingToastWiring()
        {
            string src = WindowSrc();

            Assert.That(src, Does.Contain("SourceButtonW = 108f, SourceButtonH = 42f"),
                "③ 재료 획득처 보기 108×42.");
            Assert.That(src, Does.Contain("AccentAlpha = 0.078f"), "③ 획득처 버튼 fill 알파 #58A6FF/0.078.");
            Assert.That(src, Does.Contain("UTKToastService.Show(BuildMaterialSourceToast(lacking), 4f);"),
                "③ 획득처 클릭 → 기존 UTKToastService 토스트 재사용 — 신규 토스트 시스템 신설 금지 계약.");
            Assert.That(src, Does.Contain("\"부족한 재료가 없습니다\""),
                "③ 부족 없음 분기 토스트 문구(획득처 버튼 무효 가드).");
        }

        [Test]
        public void Wire255_BuildButton_DisabledAndCheckLine()
        {
            string src = WindowSrc();

            Assert.That(src, Does.Contain("BuildButtonW = 224f, BuildButtonH = 42f"), "③ 건설하기 224×42.");
            Assert.That(src, Does.Contain("disabledButton.style.backgroundColor = new StyleColor(DisabledBoxCol);"),
                "③ 비활성 건설하기 fill #252D38(DisabledBoxCol).");
            Assert.That(src, Does.Contain("_checkLineLabel = MakeLabel(\"\", 10f, 400, TextSub, \"CheckLine\");"),
                "③ 조건 확인 라인 #8B949E(TextSub).");
            Assert.That(src, Does.Contain("✓ 부지 확보"), "③ 조건 확인 '✓ 부지 확보'.");
            Assert.That(src, Does.Contain("✓ 작업 인원"), "③ 조건 확인 '✓ 작업 인원'.");
            Assert.That(src, Does.Contain("_checkWarnLabel = MakeLabel(\"\", 10f, 400, Warn, \"CheckWarnLine\");"),
                "③ '! 재료 N종 부족' 라인 #E5AD65(Warn).");
            Assert.That(src, Does.Contain("! 재료 {lackingKinds}종 부족"),
                "③ 미충족 병기 '! 재료 N종 부족' 동적 포맷.");
        }

        // ═══════════════ ④ 시설 목록 432×565 ═══════════════

        [Test]
        public void Wire255_FacilityList_ItemSelectionColors()
        {
            string src = WindowSrc();

            Assert.That(src, Does.Contain("FacilityItemW = 420f, FacilityItemH = 101f"), "④ 항목 420×101.");
            Assert.That(src, Does.Contain("FacilityListViewportH = 5f * FacilityItemH + 4f * FacilityItemGap"),
                "④ 목록 뷰포트 537 산출(5×101 + 4×8) — truth §3 시설 목록 432×565.");
            Assert.That(src, Does.Contain("item.style.backgroundColor = new StyleColor(selected ? ItemSelectedCol : SurfaceCol);"),
                "④ 선택 #1A2839(ItemSelectedCol) / 일반 #191F27(SurfaceCol) 분기 배선.");
            Assert.That(src, Does.Contain("0x1A, 0x28, 0x39"), "④ 선택색 #1A2839 토큰.");
        }

        [Test]
        public void Wire255_FacilityList_ScrollbarTrackAndThumb()
        {
            string src = WindowSrc();

            Assert.That(src, Does.Contain("ScrollbarTrackW = 4f"), "④ scrollbar 폭 4.");
            Assert.That(src, Does.Contain("ScrollTrackCol = new Color32(0x20, 0x26, 0x2E, 0xFF);"),
                "④ track #20262E 실측 토큰.");
            Assert.That(src, Does.Contain("_itemScrollbarThumb.style.backgroundColor = new StyleColor(Accent);"),
                "④ thumb #58A6FF 배선(높이/위치는 content/viewport 비율 동기화 — 208은 정지값 예시).");
            Assert.That(src, Does.Contain("UpdateItemScrollbar();"),
                "④ 썸 실측 동기화 호출 배선.");
        }

        // ═══════════════ 기존 기능 무손상 — 배치 흐름·탭 계약 ═══════════════

        [Test]
        public void Wire255_PlacementFlowContract_Preserved()
        {
            string src = WindowSrc();

            Assert.That(src, Does.Contain("GetPlacePosition"), "배치 흐름: GetPlacePosition.");
            Assert.That(src, Does.Contain("ResolveTerritoryAt"), "배치 흐름: TerritoryDatabase.ResolveTerritoryAt.");
            Assert.That(src, Does.Contain("TryPlace"), "배치 흐름: ConstructionManager.TryPlace.");
            Assert.That(src, Does.Contain("string[] tabNames = { \"전체\", \"건설 가능\", \"재료 부족\", \"기타\" };"),
                "필터 탭 4종(전체/건설 가능/재료 부족/기타 8) 유지.");
        }
    }
}
