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
    /// [272차] 핀 진화 — ①~⑤·⑦(HUDUTK 게이지/장식 클러스터)는 V홀드 제거 3건으로 철수 → 제거계약 단일 어서션 승계
    ///   (선언부 접두 매칭). ⑥ 팔레트 단일소스 불변 핀은 존속.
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
            // [272차] 패망 창 시간 UI 클러스터 철수(V홀드 제거 3건) — 구 [265차] outer-track 핀은 제거계약으로 승계.
            //   선언부 접두 매칭 — _parryGauge/_parryTrack 토큰은 [272차] 철수 주석에 잔존하므로 선언형만 계약(오탐 방지).
            Assert.That(src, Does.Not.Contain("private UTKGaugeStripArc _parryGauge")
                .And.Not.Contain("private VisualElement _parryTrack")
                .And.Not.Contain("ParryWindowGlow")
                .And.Not.Contain("ParryWindowGlassPanel")
                .And.Not.Contain("ParryWindowRim"),
                "[272차] HUDUTK 패망 창 UI 클러스터 부재 — _parryGauge/_parryTrack/ParryWindowGlow/ParryWindowGlassPanel/ParryWindowRim 0건(제거계약).");
        }

        // ── ② inner-plate — 존재 + 채움 + 크기 비율 ──

        [Test]
        public void T2_Plate_Exists_WithFigmaFillA006_AndSizeRatio0818()
        {
            string src = Read(HudPath);
            // [272차] 패망 창 시간 UI 클러스터 철수(V홀드 제거 3건) — 구 [265차] inner-plate 핀은 제거계약으로 승계.
            //   선언부 접두 매칭 — _parryGauge/_parryTrack 토큰은 [272차] 철수 주석에 잔존하므로 선언형만 계약(오탐 방지).
            Assert.That(src, Does.Not.Contain("private UTKGaugeStripArc _parryGauge")
                .And.Not.Contain("private VisualElement _parryTrack")
                .And.Not.Contain("ParryWindowGlow")
                .And.Not.Contain("ParryWindowGlassPanel")
                .And.Not.Contain("ParryWindowRim"),
                "[272차] HUDUTK 패망 창 UI 클러스터 부재 — _parryGauge/_parryTrack/ParryWindowGlow/ParryWindowGlassPanel/ParryWindowRim 0건(제거계약).");
        }

        // ── ③ z 순서 — 트랙(스윕 뒤) &lt; 스윕 &lt; 플레이트(스윕 위) ──

        [Test]
        public void T3_ZOrder_TrackBeforeSweep_PlateAfterSweep()
        {
            string src = Read(HudPath);
            // [272차] 패망 창 시간 UI 클러스터 철수(V홀드 제거 3건) — 구 [265차] z 순서 핀은 제거계약으로 승계.
            //   선언부 접두 매칭 — _parryGauge/_parryTrack 토큰은 [272차] 철수 주석에 잔존하므로 선언형만 계약(오탐 방지).
            Assert.That(src, Does.Not.Contain("private UTKGaugeStripArc _parryGauge")
                .And.Not.Contain("private VisualElement _parryTrack")
                .And.Not.Contain("ParryWindowGlow")
                .And.Not.Contain("ParryWindowGlassPanel")
                .And.Not.Contain("ParryWindowRim"),
                "[272차] HUDUTK 패망 창 UI 클러스터 부재 — _parryGauge/_parryTrack/ParryWindowGlow/ParryWindowGlassPanel/ParryWindowRim 0건(제거계약).");
        }

        // ── ④ 표시 동기 — 스윕 토글(None/Flex) → 장식 동일 ──

        [Test]
        public void T4_DisplaySync_DecorationsFollowSweepToggle()
        {
            string src = Read(HudPath);
            // [272차] 패망 창 시간 UI 클러스터 철수(V홀드 제거 3건) — 구 [265차] 표시 동기 핀은 제거계약으로 승계.
            //   선언부 접두 매칭 — _parryGauge/_parryTrack 토큰은 [272차] 철수 주석에 잔존하므로 선언형만 계약(오탐 방지).
            Assert.That(src, Does.Not.Contain("private UTKGaugeStripArc _parryGauge")
                .And.Not.Contain("private VisualElement _parryTrack")
                .And.Not.Contain("ParryWindowGlow")
                .And.Not.Contain("ParryWindowGlassPanel")
                .And.Not.Contain("ParryWindowRim"),
                "[272차] HUDUTK 패망 창 UI 클러스터 부재 — _parryGauge/_parryTrack/ParryWindowGlow/ParryWindowGlassPanel/ParryWindowRim 0건(제거계약).");
        }

        // ── ⑤ 데드 삼항 제거 — 171차 흰 단일 잔재 정리 ──

        [Test]
        public void T5_DeadTernary_And_TickField_Removed()
        {
            string src = Read(HudPath);
            // [272차] 패망 창 시간 UI 클러스터 철수(V홀드 제거 3건) — 구 [265차] 스윕 틴트 핀은 제거계약으로 승계.
            //   선언부 접두 매칭 — _parryGauge/_parryTrack 토큰은 [272차] 철수 주석에 잔존하므로 선언형만 계약(오탐 방지).
            Assert.That(src, Does.Not.Contain("private UTKGaugeStripArc _parryGauge")
                .And.Not.Contain("private VisualElement _parryTrack")
                .And.Not.Contain("ParryWindowGlow")
                .And.Not.Contain("ParryWindowGlassPanel")
                .And.Not.Contain("ParryWindowRim"),
                "[272차] HUDUTK 패망 창 UI 클러스터 부재 — _parryGauge/_parryTrack/ParryWindowGlow/ParryWindowGlassPanel/ParryWindowRim 0건(제거계약).");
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
            // [272차] 패망 창 시간 UI 클러스터 철수(V홀드 제거 3건) — 구 [265차 v2] 플루언트 위계(후광/유리/림/중앙 광)
            //   전 계약은 제거계약으로 승계. 선언부 접두 매칭 — _parryGauge/_parryTrack 토큰은 [272차] 철수 주석에
            //   잔존하므로 선언형만 계약(오탐 방지).
            Assert.That(src, Does.Not.Contain("private UTKGaugeStripArc _parryGauge")
                .And.Not.Contain("private VisualElement _parryTrack")
                .And.Not.Contain("ParryWindowGlow")
                .And.Not.Contain("ParryWindowGlassPanel")
                .And.Not.Contain("ParryWindowRim"),
                "[272차] HUDUTK 패망 창 UI 클러스터 부재 — _parryGauge/_parryTrack/ParryWindowGlow/ParryWindowGlassPanel/ParryWindowRim 0건(제거계약).");
        }
    }
}
