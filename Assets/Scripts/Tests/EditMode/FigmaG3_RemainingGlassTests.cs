using System.Linq;
using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [G3-잔존 5창] 창 본체 크롬 글래스 전환(V8 단일값) 계약 — Figma 측 전환+재실측 완료분 코드 착지 검증.
    /// 대상: WeeklyTax(243:3) · MercenaryPaymentNotice(210:169) · DynamicEvent(246:141) ·
    ///       ArenaResult(280:163 승리/280:381 패배) · HorseTaming(302:2).
    /// 진실원: UTKTheme 공용 상수만(GlassPanelFill #161B22@0.702 / GlassPanelStroke #30363D@0.502 /
    ///   GlassStrokeWidth 1.2 / GlassRadius 14.4) — 창 로컬 하드코딩 금지.
    /// 어서션 규약: 소스 어서션(FigmaG2_TaxGlassTests 선례) + 주석 행 제외 실제 코드 라인 스캔(CodeLines 선례)
    ///   — 긍정 어서션 + 정확 API 토큰만. 컴파일/렌더 실행 판정은 QA 서브에이전트 증거로 확정.
    /// </summary>
    public class FigmaG3_RemainingGlassTests
    {
        private const string ToolkitDir = "Assets/Scripts/UI/Toolkit/";

        // [CraftingFigma315Tests 선례] 주석 행 제거 후 실제 코드 라인만 필터 — 주석 리터럴 오탐 차단.
        private static System.Collections.Generic.IEnumerable<string> CodeLines(string source, System.Func<string, bool> predicate)
        {
            return source.Split('\n')
                .Select(l => l.TrimStart())
                .Where(l => !l.StartsWith("//", System.StringComparison.Ordinal) && !l.StartsWith("///", System.StringComparison.Ordinal) && predicate(l));
        }

        private static string Src(string relativePath) => System.IO.File.ReadAllText(relativePath);

        // ── ① [G3-243:3] WeeklyTaxWindowUTK — 루트 fill 글래스 전환(보더 1.2/0.502·r14.4는 기존 진실치 무수정) ──
        [Test]
        public void T1_WeeklyTax_243_3_RootFill_Glass()
        {
            string src = Src(ToolkitDir + "WeeklyTaxWindowUTK.cs");
            Assert.That(CodeLines(src, l => l.Contains("style.backgroundColor = UTKTheme.GlassPanelFill;")).Count(), Is.EqualTo(1),
                "[243:3] 루트 style.backgroundColor = UTKTheme.GlassPanelFill(#161B22@0.702) 코드 착지 — ctor.");
            Assert.That(CodeLines(src, l => l.Contains("[G3-243:3]")).Count(), Is.GreaterThanOrEqualTo(1),
                "[G3-243:3] 마커 트레일링 주석이 붙은 실제 코드 행 착지.");
            Assert.That(CodeLines(src, l => l.Contains("tab.style.backgroundColor = active ? AccentColor : PanelBg;")).Count(), Is.EqualTo(1),
                "[기능핀] 내부 필터 탭(비활성 PanelBg #13181F) 잔존 — 루트 전환의 내부 오염 없음.");
        }

        // ── ② [G3-210:169] MercenaryPaymentNoticeUTK — 팔레트 블록 루트 fill 상수 글래스 참조 전환 ──
        [Test]
        public void T2_MercenaryPaymentNotice_210_169_PaletteRootFill_Glass()
        {
            string src = Src(ToolkitDir + "MercenaryPaymentNoticeUTK.cs");
            Assert.That(CodeLines(src, l => l.Contains("RootFill13181F = UTKTheme.GlassPanelFill;")).Count(), Is.EqualTo(1),
                "[210:169] 루트 fill 상수 RootFill13181F = UTKTheme.GlassPanelFill(#161B22@0.702) — 팔레트 블록.");
            Assert.That(CodeLines(src, l => l.Contains("_content.style.backgroundColor = new StyleColor(RootFill13181F);")).Count(), Is.EqualTo(1),
                "[210:169] 루트 대입이 글래스 상수 경유 코드 착지 — 기존 대입 경로 승계.");
            Assert.That(CodeLines(src, l => l.Contains("[G3-210:169]")).Count(), Is.GreaterThanOrEqualTo(1),
                "[G3-210:169] 마커 트레일링 주석이 붙은 실제 코드 행 착지.");
            Assert.That(CodeLines(src, l => l.Contains("ChromeStroke502 = new Color(0x30 / 255f, 0x36 / 255f, 0x3D / 255f, 0.502f);")).Count(), Is.EqualTo(1),
                "[기능핀] 내부 스트로크 ChromeStroke502 #30363D@0.502 잔존 — 내부 요소 무수정.");
        }

        // ── ③ [G3-246:141] DynamicEventUTK — 패널 카드 fill/보더두께 글래스 + r6 → GlassRadius 계약 진화 ──
        [Test]
        public void T3_DynamicEvent_246_141_CardChrome_Glass()
        {
            string src = Src(ToolkitDir + "DynamicEventUTK.cs");
            Assert.That(CodeLines(src, l => l.Contains("card.style.backgroundColor = new StyleColor(UTKTheme.GlassPanelFill);")).Count(), Is.EqualTo(1),
                "[246:141] 패널 fill new StyleColor(UTKTheme.GlassPanelFill)(#161B22@0.702) 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("UTKTheme.ApplyElementBorder(card, UTKTheme.BorderChrome, UTKTheme.GlassStrokeWidth);")).Count(), Is.EqualTo(1),
                "[246:141] 보더 두께 UTKTheme.GlassStrokeWidth(1.2) 코드 착지 — 색 BorderChrome 유지.");
            Assert.That(CodeLines(src, l => l.Contains("UTKTheme.GlassRadius")).Count(), Is.GreaterThanOrEqualTo(4),
                "[246:141] 카드 4면 반경 UTKTheme.GlassRadius(r14.4) 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("[G3-246:141]")).Count(), Is.GreaterThanOrEqualTo(2),
                "[G3-246:141] 마커 착지(fill + 보더두께 행).");
            Assert.That(CodeLines(src, l => l.Contains("[계약 진화 G3]")).Count(), Is.GreaterThanOrEqualTo(1),
                "[계약 진화 G3] r6 → GlassRadius 전환 근거 주석(Figma 246:141 r14.4 재실측) 착지.");
        }

        // ── ④ [G3-280:163]/[G3-280:381] ArenaResultWindowUTK — 루트 ApplyFigmaGlass 전환(승리/패배 공용 경로) ──
        [Test]
        public void T4_ArenaResult_280_163_381_RootGlassChrome()
        {
            string src = Src(ToolkitDir + "ArenaResultWindowUTK.cs");
            Assert.That(CodeLines(src, l => l.Contains("UTKTheme.ApplyFigmaGlass(root);")).Count(), Is.EqualTo(1),
                "[280:163/280:381] 루트(ArenaResultRoot) UTKTheme.ApplyFigmaGlass 코드 착지 — fill+stroke w1.2+r14.4 일괄, 승리/패배 공용 경로 1회.");
            Assert.That(CodeLines(src, l => l.Contains("[G3-280:163]")).Count(), Is.GreaterThanOrEqualTo(1),
                "[G3-280:163] 승리 경로 마커 착지.");
            Assert.That(CodeLines(src, l => l.Contains("[G3-280:381]")).Count(), Is.GreaterThanOrEqualTo(1),
                "[G3-280:381] 패배 경로 마커 착지.");
            Assert.That(CodeLines(src, l => l.Contains("root.style.backgroundColor = new StyleColor(RootBg);")).Count(), Is.EqualTo(1),
                "[기능핀] 기존 루트 RootBg 크롬 유지 — ApplyFigmaGlass 오버라이드 승계(ArenaWindowUTK G2 선례).");
            Assert.That(CodeLines(src, l => l.Contains("PanelBg = new Color(0.07f, 0.09f, 0.12f, 1f);")).Count(), Is.EqualTo(1),
                "[기능핀] 내부 좌우 판 PanelBg 잔존 — 루트 전환의 내부 오염 없음.");
        }

        // ── ⑤ [G3-302:2] HorseTamingUTK — 프레임 fill/stroke 글래스 전환 + r14.4 = GlassRadius 승계 ──
        [Test]
        public void T5_HorseTaming_302_2_FrameChrome_Glass()
        {
            string src = Src(ToolkitDir + "HorseTamingUTK.cs");
            Assert.That(CodeLines(src, l => l.Contains("FrameBg = UTKTheme.GlassPanelFill;")).Count(), Is.EqualTo(1),
                "[302:2] 프레임 fill 상수 FrameBg = UTKTheme.GlassPanelFill(#161B22@0.702) — 팔레트 블록.");
            Assert.That(CodeLines(src, l => l.Contains("style.backgroundColor = new StyleColor(FrameBg);")).Count(), Is.EqualTo(1),
                "[302:2] 루트 fill 대입이 글래스 상수 경유 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = UTKTheme.GlassStrokeWidth;")).Count(), Is.EqualTo(1),
                "[302:2] 루트 4면 보더 UTKTheme.GlassStrokeWidth(1.2) 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("new StyleColor(UTKTheme.GlassPanelStroke)")).Count(), Is.EqualTo(1),
                "[302:2] 루트 4면 보더색 UTKTheme.GlassPanelStroke(#30363D@0.5) 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = UTKTheme.GlassRadius;")).Count(), Is.EqualTo(1),
                "[302:2] 루트 4면 반경 UTKTheme.GlassRadius(r14.4) 코드 착지 — 진실치 동일 토큰 승계.");
            Assert.That(CodeLines(src, l => l.Contains("[G3-302:2]")).Count(), Is.GreaterThanOrEqualTo(1),
                "[G3-302:2] 마커 트레일링 주석이 붙은 실제 코드 행 착지.");
            Assert.That(CodeLines(src, l => l.Contains("FrameStroke = Hex(0x30363D);")).Count(), Is.EqualTo(1),
                "[기능핀] 내부 카드/divider 스트로크 FrameStroke #30363D 불투명 잔존 — 루트 전환의 내부 오염 없음.");
        }
    }
}
