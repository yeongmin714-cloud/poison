using NUnit.Framework;
using System.IO;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [265차] 패망 창 아크 게이지 Figma 정합 계약테스트 — docs/265_ROUND_SPEC.md UTK 정합 계약(흰 단일 유지).
    /// 피그마 진실원: 루트 프레임 360:112 "패링 타이밍 게이지 (HUD)" — 표시 크기 99px(GaugeSize 137.6 × 0.72).
    /// ①outer-track(흰 @0.08 채움+@0.10 테두리 1px) ②inner-plate(흰 @0.06·스윕 rect의 0.818배)
    /// ③z 순서(트랙 &lt; 스윕 &lt; 플레이트) ④display 동기(스윕 토글 → 장식 동일)
    /// ⑤데드 삼항 제거(171차 흰 단일로 양분기 동일색 잔재) ⑥ParryWhite 단일소스 불변(205차 계약 승계).
    /// 소스계약(핀) 테스트 — 런타임 행위는 Play 게이트(별도).
    /// </summary>
    public class ParryGaugeFigma265Tests
    {
        private const string HudPath = "Assets/Scripts/UI/Toolkit/HUDUTK.cs";
        private const string PalettePath = "Assets/Scripts/Systems/FXPalette.cs";

        private static string Read(string path)
        {
            var full = Path.Combine(UnityEngine.Application.dataPath, path.Replace("Assets/", ""));
            return File.Exists(full) ? File.ReadAllText(full) : "";
        }

        // ── ① outer-track — 존재 + 피그마 채움/테두리 ──

        [Test]
        public void T1_Track_Exists_WithFigmaFillA008_AndBorderA010()
        {
            string src = Read(HudPath);
            Assert.That(src, Does.Contain("private VisualElement _parryTrack"),
                "[265차] outer-track 필드 신설 — 절차 VisualElement(텍스처 불요).");
            Assert.That(src, Does.Contain("\"ParryWindowTrack\""),
                "[265차] 트랙 요소명 핀 — 장식 식별.");
            Assert.That(src, Does.Contain("new Color(1f, 1f, 1f, 0.08f)"),
                "[265차] 트랙 채움 = 흰 a0.08(피그마 outer-track fill).");
            Assert.That(src, Does.Contain("new Color(1f, 1f, 1f, 0.10f)"),
                "[265차] 트랙 테두리 = 흰 a0.10(피그마 1px 스트로크).");
            Assert.That(src, Does.Contain("_parryTrack.style.borderBottomWidth = 1f"),
                "[265차] 트랙 테두리 1px — 4변.");
            Assert.That(src, Does.Contain("[265차] 피그마 정합(프레임 360:112)"),
                "[265차] 색 상수 정합 근거 주석 — _hpColor/_stColor 선례 블록.");
        }

        // ── ② inner-plate — 존재 + 채움 + 크기 비율 ──

        [Test]
        public void T2_Plate_Exists_WithFigmaFillA006_AndSizeRatio0818()
        {
            string src = Read(HudPath);
            Assert.That(src, Does.Contain("private VisualElement _parryPlate"),
                "[265차] inner-plate 필드 신설 — 절차 VisualElement(텍스처 불요).");
            Assert.That(src, Does.Contain("\"ParryWindowPlate\""),
                "[265차] 플레이트 요소명 핀 — 장식 식별.");
            Assert.That(src, Does.Contain("new Color(1f, 1f, 1f, 0.06f)"),
                "[265차] 플레이트 채움 = 흰 a0.06(피그마 inner-plate — 중앙 비움, 아이콘 없음).");
            Assert.That(src, Does.Contain("0.818f"),
                "[265차] 플레이트 크기 = 스윕 rect의 0.818배(피그마 81px/99px).");
        }

        // ── ③ z 순서 — 트랙(스윕 뒤) &lt; 스윕 &lt; 플레이트(스윕 위) ──

        [Test]
        public void T3_ZOrder_TrackBeforeSweep_PlateAfterSweep()
        {
            string src = Read(HudPath);
            int trackIdx = src.IndexOf("Add(_parryTrack);");
            int sweepIdx = src.IndexOf("Add(_parryGauge);");
            int plateIdx = src.IndexOf("Add(_parryPlate);");
            Assert.That(trackIdx, Is.GreaterThanOrEqualTo(0), "[265차] 트랙 Add 배선 존재.");
            Assert.That(sweepIdx, Is.GreaterThanOrEqualTo(0), "[265차] 스윕 Add 배선 존재.");
            Assert.That(plateIdx, Is.GreaterThanOrEqualTo(0), "[265차] 플레이트 Add 배선 존재.");
            Assert.That(trackIdx, Is.LessThan(sweepIdx),
                "[265차] z 순서 — 트랙이 스윕보다 먼저 Add(스윕 뒤 렌더).");
            Assert.That(plateIdx, Is.GreaterThan(sweepIdx),
                "[265차] z 순서 — 플레이트가 스윕보다 나중 Add(스윕 위 렌더).");
        }

        // ── ④ 표시 동기 — 스윕 토글(None/Flex) → 장식 동일 ──

        [Test]
        public void T4_DisplaySync_DecorationsFollowSweepToggle()
        {
            string src = Read(HudPath);
            Assert.That(src, Does.Contain("_parryTrack.style.display != DisplayStyle.None"),
                "[265차] 스윕 None → 트랙 None 동기.");
            Assert.That(src, Does.Contain("_parryPlate.style.display != DisplayStyle.None"),
                "[265차] 스윕 None → 플레이트 None 동기.");
            Assert.That(src, Does.Contain("_parryTrack.style.display != DisplayStyle.Flex"),
                "[265차] 스윕 Flex → 트랙 Flex 동기.");
            Assert.That(src, Does.Contain("_parryPlate.style.display != DisplayStyle.Flex"),
                "[265차] 스윕 Flex → 플레이트 Flex 동기.");
        }

        // ── ⑤ 데드 삼항 제거 — 171차 흰 단일 잔재 정리 ──

        [Test]
        public void T5_DeadTernary_And_TickField_Removed()
        {
            string src = Read(HudPath);
            Assert.That(src, Does.Not.Contain("perfect ? new Color(FXPalette.ParryWhite"),
                "[265차] 데드 삼항(양분기 동일색) 제거 — 171차 무효화 잔재 정리.");
            Assert.That(src, Does.Not.Contain("_parryGaugePerfectPhase"),
                "[265차] 데드 색 틱 필드 제거 — 사용처 0.");
            Assert.That(src, Does.Contain("_parryGauge.style.unityBackgroundImageTintColor = new StyleColor(_parrySweepColor);"),
                "[265차] 스윕 틴트 = 단일 할당(ParryWhite 원장 기반 _parrySweepColor).");
        }

        // ── ⑥ ParryWhite 단일 소스 불변 — 205차 계약 승계 ──

        [Test]
        public void T6_ParryWhite_Palette_SingleSource_Invariant()
        {
            string palette = Read(PalettePath);
            Assert.That(palette, Does.Contain("public static readonly Color ParryWhite = new Color(1f, 1f, 1f, 0.85f);"),
                "[205차 승계] FXPalette.ParryWhite=(1,1,1,0.85) 단일 소스 불변 — 순백 팔레트 계약(171차 §6).");
        }

        // ── ⑦ [265차 v2] 플루언트 위계 — 피그마 362:133~145 정합(흰 단일, 알파층만) ──

        [Test]
        public void T7_FluentLayers_V2_PinContract()
        {
            string src = Read(HudPath);
            // 후광 3층 — halo-outer/mid/inner(362:133~135)
            Assert.That(src, Does.Contain("private VisualElement _parryGlowA"), "[265차 v2] 후광 외층 필드.");
            Assert.That(src, Does.Contain("\"ParryWindowGlowA\""), "[265차 v2] 후광 외층 요소명 핀.");
            Assert.That(src, Does.Contain("new Color(1f, 1f, 1f, 0.02f)"), "[265차 v2] halo-outer 흰 @0.02.");
            Assert.That(src, Does.Contain("new Color(1f, 1f, 1f, 0.03f)"), "[265차 v2] halo-mid 흰 @0.03.");
            Assert.That(src, Does.Contain("new Color(1f, 1f, 1f, 0.04f)"), "[265차 v2] halo-inner 흰 @0.04.");
            // 유리 판 — glass-panel(362:136)
            Assert.That(src, Does.Contain("\"ParryWindowGlassPanel\""), "[265차 v2] 유리 판 요소명 핀.");
            Assert.That(src, Does.Contain("new Color(1f, 1f, 1f, 0.05f)"), "[265차 v2] glass-panel 채움 흰 @0.05.");
            Assert.That(src, Does.Contain("new Color(1f, 1f, 1f, 0.12f)"), "[265차 v2] glass-panel 에지 흰 @0.12.");
            // 림 하이라이트 — rim-highlight(362:137)
            Assert.That(src, Does.Contain("\"ParryWindowRim\""), "[265차 v2] 림 요소명 핀.");
            Assert.That(src, Does.Contain("new Color(1f, 1f, 1f, 0.01f)"), "[265차 v2] rim 채움 흰 @0.01.");
            Assert.That(src, Does.Contain("new Color(1f, 1f, 1f, 0.20f)"), "[265차 v2] rim 림 흰 @0.20.");
            // 중앙 광 2층 — center-light-outer/inner(362:143~144)
            Assert.That(src, Does.Contain("\"ParryWindowCenterLightA\""), "[265차 v2] 중앙 광 외층 요소명 핀.");
            Assert.That(src, Does.Contain("\"ParryWindowCenterLightB\""), "[265차 v2] 중앙 광 내층 요소명 핀.");
            Assert.That(src, Does.Contain("new Color(1f, 1f, 1f, 0.06f)"), "[265차 v2] center-light-inner 흰 @0.06.");
            // 크기비 리터럴 — 피그마 px 출처 보존
            Assert.That(src, Does.Contain("(150f / 99f)"), "[265차 v2] halo-outer 150/99 비율 리터럴.");
            Assert.That(src, Does.Contain("(134f / 99f)"), "[265차 v2] halo-mid 134/99.");
            Assert.That(src, Does.Contain("(118f / 99f)"), "[265차 v2] halo-inner 118/99.");
            Assert.That(src, Does.Contain("(108f / 99f)"), "[265차 v2] glass-panel 108/99.");
            Assert.That(src, Does.Contain("(100f / 99f)"), "[265차 v2] rim 100/99.");
            Assert.That(src, Does.Contain("(72f / 99f)"), "[265차 v2] center-light-outer 72/99.");
            Assert.That(src, Does.Contain("(48f / 99f)"), "[265차 v2] center-light-inner 48/99.");
            // z — 후광/유리/림은 트랙보다 먼저, 중앙 광은 플레이트보다 나중
            int glowIdx = src.IndexOf("Add(_parryGlowA);");
            int trackIdx = src.IndexOf("Add(_parryTrack);");
            int plateIdx = src.IndexOf("Add(_parryPlate);");
            int clBIdx = src.IndexOf("Add(_parryCenterLightB);");
            Assert.That(glowIdx, Is.GreaterThanOrEqualTo(0), "[265차 v2] 후광 Add 배선.");
            Assert.That(clBIdx, Is.GreaterThanOrEqualTo(0), "[265차 v2] 중앙 광 Add 배선.");
            Assert.That(glowIdx, Is.LessThan(trackIdx), "[265차 v2] z — 후광이 트랙보다 아래.");
            Assert.That(clBIdx, Is.GreaterThan(plateIdx), "[265차 v2] z — 중앙 광이 플레이트 위.");
            // 표시 동기 — 신규 7종 일괄 토글 헬퍼
            Assert.That(src, Does.Contain("private void SyncParryLayersDisplay(DisplayStyle state)"), "[265차 v2] 표시 동기 헬퍼 정의.");
            Assert.That(src, Does.Contain("SyncParryLayersDisplay(DisplayStyle.None)"), "[265차 v2] 스윕 None → 플루언트 레이어 None.");
            Assert.That(src, Does.Contain("SyncParryLayersDisplay(DisplayStyle.Flex)"), "[265차 v2] 스윕 Flex → 플루언트 레이어 Flex.");
            // 위치 동기 — 헬퍼 호출
            Assert.That(src, Does.Contain("private void SyncParryLayer(VisualElement el, float pleft, float ptop, float baseSize, float ratio)"), "[265차 v2] rect 동기 헬퍼 정의.");
            Assert.That(src, Does.Contain("SyncParryLayer(_parryGlowA, pleft, ptop, psize * k, 150f / 99f)"), "[265차 v2] 후광 rect 동기 배선.");
            // 흰 단일 — v2 색 상수 블록 근거 주석(색상 발명 없음의 정합 근거)
            Assert.That(src, Does.Contain("[265차 v2] 플루언트 위계 — 피그마 362:133~145(흰 단일 계약, 알파만 변조)"), "[265차 v2] 색 상수 블록 정합 근거 주석.");
        }
    }
}
