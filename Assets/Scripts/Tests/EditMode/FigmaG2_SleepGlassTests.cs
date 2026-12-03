using System.Linq;
using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [G2-227:262] SleepPanelUTK 수면 시스템 패널(624×1101) — 창 본체(루트 패널) 크롬 글래스 전환 계약.
    /// 단일 소스: Figma 227:262 "수면 시스템 패널"(624×1101) — Figma 측 전환 완료 실측
    ///   (루트 fill #161B22@0.702 · 스트로크 #30363D@0.502 w1.2 · r14.4).
    /// 전환 범위 특이사항: 루트 테두리(#30363D@0.502 sw1.2)는 [144차 P7-SLP #4]에서 이미 정합 —
    ///   이 배치에서 남은 것은 루트 fill(불투명 #13181F → 글래스)과 radius(14 → 14.4) 뿐.
    /// 진실원: UTKTheme 공용 상수만(GlassPanelFill/GlassRadius) — 창 로컬 하드코딩 금지.
    /// 어서션 규약: 소스 어서션(SleepPanelFigmaTests 선례) + 주석 행 제외 실제 코드 라인 스캔(CraftingFigma315Tests CodeLines 선례)
    ///   — 긍정 어서션 + 정확 API 토큰만. 컴파일/렌더 실행 판정은 QA 서브에이전트 증거로 확정.
    /// </summary>
    public class FigmaG2_SleepGlassTests
    {
        private const string SrcPath = "Assets/Scripts/UI/Toolkit/SleepPanelUTK.cs";
        private const string Marker = "[G2-227:262]";

        private static string Src() => System.IO.File.ReadAllText(SrcPath);

        // [CraftingFigma315Tests 선례] 주석 행 제거 후 실제 코드 라인만 필터 — 주석 리터럴 오탐 차단.
        private static System.Collections.Generic.IEnumerable<string> CodeLines(string source, System.Func<string, bool> predicate)
        {
            return source.Split('\n')
                .Select(l => l.TrimStart())
                .Where(l => !l.StartsWith("//", System.StringComparison.Ordinal) && !l.StartsWith("///", System.StringComparison.Ordinal) && predicate(l));
        }

        // ── ① 루트 본체 fill — 글래스 #161B22@0.702 코드 착지 ──
        [Test]
        public void T1_RootFill_GlassPanelFill_Token()
        {
            string src = Src();
            Assert.That(CodeLines(src, l => l.Contains("style.backgroundColor = new StyleColor(UTKTheme.GlassPanelFill);")).Count(), Is.EqualTo(1),
                "[227:262] 루트 본체 fill UTKTheme.GlassPanelFill 경유 코드 착지(글래스 #161B22@0.702) — ctor.");
            Assert.That(CodeLines(src, l => l.Contains("UTKTheme.GlassPanelFill")).Count(), Is.GreaterThanOrEqualTo(1),
                "[227:262] 본체 fill UTKTheme.GlassPanelFill 공용 상수 참조 코드 착지.");
        }

        // ── ② 루트 반경 — 글래스 r14.4 상수 참조 + 루트 4면 대입 경로 생존 ──
        [Test]
        public void T2_RootRadius_GlassRadius_Token()
        {
            string src = Src();
            Assert.That(CodeLines(src, l => l.Contains("private const float WinRadius = UTKTheme.GlassRadius;")).Count(), Is.EqualTo(1),
                "[227:262] 루트 radius 상수 WinRadius = UTKTheme.GlassRadius(r14.4) 단일 참조 — 창 로컬 하드코딩 폐기.");
            Assert.That(CodeLines(src, l => l.Contains("style.borderTopLeftRadius = style.borderTopRightRadius = WinRadius;")).Count(), Is.EqualTo(1),
                "[227:262] 루트 반경 상면 대입 경로 생존(글래스 r14.4 도달).");
            Assert.That(CodeLines(src, l => l.Contains("style.borderBottomLeftRadius = style.borderBottomRightRadius = WinRadius;")).Count(), Is.EqualTo(1),
                "[227:262] 루트 반경 하면 대입 경로 생존(글래스 r14.4 도달).");
        }

        // ── ③ 선행 계약 무훼손 — [144차 P7-SLP #4] 루트 테두리(#30363D@0.502 sw1.2) 원본 유지 ──
        [Test]
        public void T3_PrecedingBorderContract_Intact()
        {
            string src = Src();
            int markerHits = 0;
            foreach (var line in src.Split('\n'))
            {
                var t = line.TrimStart();
                if (t.StartsWith("//", System.StringComparison.Ordinal) && t.Contains("[144차 P7-SLP #4]"))
                    markerHits++;
            }
            Assert.That(markerHits, Is.GreaterThanOrEqualTo(1),
                "[144차 P7-SLP #4] 루트 테두리 선행 계약 주석 유지(227:262) — G2 전환 무훼손 증명.");
            Assert.That(CodeLines(src, l => l.Contains("style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = 1.2f;")).Count(), Is.EqualTo(1),
                "[144차 P7-SLP #4] 루트 테두리 두께 1.2 원본 라인 유지 — G2 전환 범위 외 무수정.");
            Assert.That(CodeLines(src, l => l.Contains("style.borderTopColor = style.borderBottomColor = new StyleColor(StrokeSub);")).Count(), Is.EqualTo(1),
                "[144차 P7-SLP #4] 루트 테두리색 StrokeSub(#30363D@0.502) 대입 — 상면/하면 원본 유지.");
            Assert.That(CodeLines(src, l => l.Contains("style.borderLeftColor = style.borderRightColor = new StyleColor(StrokeSub);")).Count(), Is.EqualTo(1),
                "[144차 P7-SLP #4] 루트 테두리색 StrokeSub(#30363D@0.502) 대입 — 좌면/우면 원본 유지.");
            Assert.That(CodeLines(src, l => l.Contains("Color StrokeSub    = new Color(0x30 / 255f, 0x36 / 255f, 0x3D / 255f, 0.502f);")).Count(), Is.EqualTo(1),
                "[144차 P7-SLP] StrokeSub 진실치 상수(#30363D@0.502) 원본 유지.");
        }

        // ── ④ 마커 착지 — 실제 코드 행(트레일링 주석) 스캔 ──
        [Test]
        public void T4_Marker_Landing()
        {
            string src = Src();
            Assert.That(CodeLines(src, l => l.Contains(Marker)).Count(), Is.GreaterThanOrEqualTo(2),
                "[G2-227:262] 마커가 붙은 실제 코드 행 착지(radius 상수 + fill 전환) — 주석 행 제외 스캔.");
        }

        // ── ⑤ 기능 핀 무수정 증명 — 창 기하/프레임리스/내부 칩·버튼 토큰 원본 유지 ──
        [Test]
        public void T5_FunctionPins_Untouched()
        {
            string src = Src();
            Assert.That(CodeLines(src, l => l.Contains("private const float WinW = 624f;")).Count(), Is.EqualTo(1),
                "[기능핀] 창 624 기하 상수 생존(227:262).");
            Assert.That(CodeLines(src, l => l.Contains("private const float WinH = 1101f;")).Count(), Is.EqualTo(1),
                "[기능핀] 창 1101 기하 상수 생존(227:262).");
            Assert.That(CodeLines(src, l => l.Contains("SetChrome(UTKWindowChrome.Frameless);")).Count(), Is.EqualTo(1),
                "[기능핀] Frameless 크롬 경로 유지 — TitleBar 없는 자체 헤더 구조 계약.");
            Assert.That(CodeLines(src, l => l.Contains("Color CardBg     = new Color(1f, 1f, 1f, 0.02f);")).Count(), Is.EqualTo(1),
                "[기능핀] 내부 칩 CardBg white@2% 인셋 잔존 — 내부 요소 무수정.");
            Assert.That(CodeLines(src, l => l.Contains("Color IconBg     = new Color(0x1C / 255f, 0x23 / 255f, 0x2C / 255f, 1f);")).Count(), Is.EqualTo(1),
                "[기능핀] 내부 칩 IconBg #1C232C 불투명 잔존.");
            Assert.That(CodeLines(src, l => l.Contains("Color BtnTextDark = new Color(0x0B / 255f, 0x0E / 255f, 0x14 / 255f, 1f);")).Count(), Is.EqualTo(1),
                "[기능핀] 버튼 글리프 BtnTextDark #0B0E14 잔존.");
            Assert.That(CodeLines(src, l => l.Contains("Color WinBg      = new Color(0x13 / 255f, 0x18 / 255f, 0x1F / 255f, 1f);")).Count(), Is.EqualTo(1),
                "[기능핀] WinBg #13181F 상수 잔존 — 시작버튼 컷아웃(cutColor ?? WinBg)용 원본 유지.");
            Assert.That(CodeLines(src, l => l.Contains("cut.style.backgroundColor = new StyleColor(cutColor ?? WinBg);")).Count(), Is.EqualTo(1),
                "[기능핀] 시작버튼 컷아웃 WinBg 사용 경로 생존 — G2 fill 전환의 내부 오염 없음.");
            Assert.That(src, Does.Contain("\"지금 저장\""), "기능핀 — 슬롯 행 저장 버튼 문구 생존.");
            Assert.That(src, Does.Contain("저장 후 수면 시작"), "기능핀 — 실행 버튼 문구 생존.");
        }
    }
}
