using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [G2-269:322] 훈련소 창 본체 글래스 크롬(V8 단일값) 소스 계약 — TrainingHallWindowUTK.cs.
    ///
    /// Figma 269:322 '훈련소 병사 훈련 관리' 1600×1040 루트 글래스 진실치(fill #161B22@0.702 · 스트로크
    /// #30363D@0.502 w1.2 · r14.4 — 실측 검증됨)를 공용 상수 참조로 고정한다(창당 하드코딩 금지).
    /// 루트는 투명 호스트 계약(backgroundColor alpha0) 유지로 본체 전환 금지(G1 ShopWindow 선례) —
    /// 본체 크롬 전환은 SoldierRoster/TrainingProgress 한정, ApplyGlassChrome() 오버라이드 승계.
    /// 낱 단어 어서션(주석 오탐) 금지 — 정확 API 토큰만 단정.
    /// </summary>
    public sealed class FigmaG2_TrainingHallGlassTests
    {
        private static string Src() => System.IO.File.ReadAllText("Assets/Scripts/UI/Toolkit/TrainingHallWindowUTK.cs");

        [Test]
        public void GlassChrome_Method_Created_And_Wired()
        {
            var src = Src();
            Assert.That(src, Does.Contain("private void ApplyGlassChrome()"), "글래스 크롬 오버라이드 메서드 신설.");
            Assert.That(src, Does.Contain("ApplyGlassChrome();"), "ctor 말미 호출 배선.");
            Assert.That(src, Does.Contain("[G2-269:322]"), "변경 마커.");
        }

        [Test]
        public void GlassChrome_Uses_V8_Shared_Constants()
        {
            var src = Src();
            Assert.That(src, Does.Contain("new StyleColor(UTKTheme.GlassPanelFill)"), "본체 fill #161B22@0.702 — V8 단일값(공용 상수).");
            Assert.That(src, Does.Contain("new StyleColor(UTKTheme.GlassPanelStroke)"), "4면 보더 #30363D@0.502 — V8 단일값(공용 상수).");
            Assert.That(src, Does.Contain("= UTKTheme.GlassStrokeWidth"), "보더 폭 1.2 — V8 단일값(공용 상수).");
            Assert.That(src, Does.Contain("= UTKTheme.GlassRadius"), "라운드 14.4 — V8 단일값(공용 상수).");
        }

        [Test]
        public void GlassChrome_Body_Panels_Only_RootHost_Preserved()
        {
            var src = Src();
            Assert.That(src, Does.Contain("this.Q(\"SoldierRoster\")"), "좌 본체 패널(병사 명부) 대상.");
            Assert.That(src, Does.Contain("this.Q(\"TrainingProgress\")"), "우 본체 패널(훈련 진행 현황) 대상.");
            Assert.That(src, Does.Contain("style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0f));"),
                "루트 투명 호스트 계약 유지 — 루트 본체 전환 금지(G1 ShopWindow 선례).");
            Assert.That(src, Does.Contain("panel.style.backgroundColor = new StyleColor(PanelBg);"),
                "기존 본체 대입 라인 유지 — 오버라이드 승계(원본 삭제 금지, 최소 변경).");
        }
    }
}
