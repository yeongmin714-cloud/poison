using System.Linq;
using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [G2-244:281] RecommendedTaxWindowUTK 단일 영지 세금 관리 창(624×974) — 창 본체(루트 패널) 크롬 글래스 전환 계약.
    /// 단일 소스: Figma 244:281 "단일 영지 세금 관리 패널"(624×974) — Figma 측 전환 완료 실측
    ///   (루트 fill #161B22@0.702 · 스트로크 #30363D@0.502 w1.2 · r14.4).
    /// 진실원: UTKTheme 공용 상수만(GlassPanelFill/GlassPanelStroke/GlassStrokeWidth/GlassRadius) — 창 로컬 하드코딩 금지.
    /// 어서션 규약: 소스 어서션(SleepPanelFigmaTests 선례) + 주석 행 제외 실제 코드 라인 스캔(CraftingFigma315Tests CodeLines 선례)
    ///   — 긍정 어서션 + 정확 API 토큰만. 컴파일/렌더 실행 판정은 QA 서브에이전트 증거로 확정.
    /// </summary>
    public class FigmaG2_TaxGlassTests
    {
        private const string SrcPath = "Assets/Scripts/UI/Toolkit/RecommendedTaxWindowUTK.cs";
        private const string Marker = "[G2-244:281]";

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
            Assert.That(CodeLines(src, l => l.Contains("private static readonly Color PanelBg = UTKTheme.GlassPanelFill;")).Count(), Is.EqualTo(1),
                "[244:281] 루트 본체 fill 상수 PanelBg = UTKTheme.GlassPanelFill 단일 참조(글래스 #161B22@0.702) — 상수 블록.");
            Assert.That(CodeLines(src, l => l.Contains("style.backgroundColor = PanelBg;")).Count(), Is.EqualTo(1),
                "[244:281] 루트 style.backgroundColor = PanelBg(글래스 fill 경유) 코드 착지 — ctor.");
            Assert.That(CodeLines(src, l => l.Contains("UTKTheme.GlassPanelFill")).Count(), Is.GreaterThanOrEqualTo(1),
                "[244:281] 본체 fill UTKTheme.GlassPanelFill 경유 코드 착지.");
        }

        // ── ② 루트 보더/반경 — 글래스 4면 토큰 코드 착지 ──
        [Test]
        public void T2_RootBorder_GlassStrokeAndRadius_Tokens()
        {
            string src = Src();
            Assert.That(CodeLines(src, l => l.Contains("style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = UTKTheme.GlassStrokeWidth;")).Count(), Is.EqualTo(1),
                "[244:281] 루트 4면 보더 UTKTheme.GlassStrokeWidth(1.2) 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = UTKTheme.GlassPanelStroke;")).Count(), Is.EqualTo(1),
                "[244:281] 루트 4면 보더색 UTKTheme.GlassPanelStroke(#30363D@0.502) 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = UTKTheme.GlassRadius;")).Count(), Is.EqualTo(1),
                "[244:281] 루트 4면 반경 UTKTheme.GlassRadius(r14.4) 코드 착지.");
        }

        // ── ③ 마커 착지 — 주석 행 + 실제 코드 행(트레일링 주석) 양쪽 ──
        [Test]
        public void T3_Marker_Landing()
        {
            string src = Src();
            int commentHits = 0;
            foreach (var line in src.Split('\n'))
            {
                var t = line.TrimStart();
                if (t.StartsWith("//", System.StringComparison.Ordinal) && t.Contains(Marker))
                    commentHits++;
            }
            Assert.That(commentHits, Is.GreaterThanOrEqualTo(2),
                "[G2-244:281] 마커 주석 행 착지(상수 블록 + ctor 전환 블록) — 주석 행 한정 스캔.");
            Assert.That(CodeLines(src, l => l.Contains(Marker)).Count(), Is.GreaterThanOrEqualTo(4),
                "[G2-244:281] 마커 트레일링 주석이 붙은 실제 코드 행 착지(fill/보더 두께/보더색/반경).");
        }

        // ── ④ 기능 핀 무수정 증명 — 창 기하/프레임리스/내부 요소 토큰 원본 유지(글래스는 루트 크롬 색 한정) ──
        [Test]
        public void T4_FunctionPins_Untouched()
        {
            string src = Src();
            Assert.That(CodeLines(src, l => l.Contains("private static readonly Vector2 WinSize = new Vector2(624, 974);")).Count(), Is.EqualTo(1),
                "[기능핀] 창 624×974 기하 상수 생존(244:281).");
            Assert.That(CodeLines(src, l => l.Contains("SetChrome(UTKWindowChrome.Frameless);")).Count(), Is.EqualTo(1),
                "[기능핀] Frameless 크롬 경로 유지 — 루트 패널 직접 크롬 계약.");
            Assert.That(CodeLines(src, l => l.Contains("Color PanelSub = new Color(0.11f, 0.137f, 0.173f, 1f);")).Count(), Is.EqualTo(1),
                "[기능핀] 내부 칩 PanelSub #1C232C 불투명 잔존 — 내부 요소 무수정.");
            Assert.That(CodeLines(src, l => l.Contains("Color StrokeColor = new Color(0.188f, 0.212f, 0.239f, 1f);")).Count(), Is.EqualTo(1),
                "[기능핀] 내부 요소(영지 링/섹션/버튼) 보더 StrokeColor #30363D 불투명 잔존 — 루트 전환의 내부 오염 없음.");
            Assert.That(CodeLines(src, l => l.Contains("private const float TrackSpan = 493.6f;")).Count(), Is.EqualTo(1),
                "[기능핀] 슬라이더 기하 TrackSpan 493.6 생존 — 기능/기하 무변경.");
            Assert.That(CodeLines(src, l => l.Contains("Color AccentColor = new Color(0.345f, 0.651f, 1f, 1f);")).Count(), Is.EqualTo(1),
                "[기능핀] 강조색 AccentColor #58A6FF 잔존.");
        }
    }
}
