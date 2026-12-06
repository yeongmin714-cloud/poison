using System.Linq;
using System.Reflection;
using NUnit.Framework;
using ProjectName.UI.Toolkit;
using UnityEngine;
using UnityEngine.UIElements;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [251차 C6 Figma 315:236] CraftingWindowUTK 크래프트 테이블 창(1060×660) — 창 크롬 글래스 전환 계약 핀.
    /// 단일 소스: Figma 프레임 315:236 "크래프트 테이블"(1060×660) — docs/figma_gap_251/creation-log.md §315:236 진실치.
    ///  ① 본체 크롬 — fill #161B22@0.702(UTKTheme.GlassPanelFill) · r14.4(4면, UTKTheme.GlassRadius) · 보더 1.2 #30363D@0.502(UTKTheme.GlassPanelStroke)
    ///  ② 타이틀바/닫기 — TitleBar #1C232C@0.702(창 로컬 칩) + 하단 보더 1 #30363D@0.502 · CloseButton #1C232C@0.702 보더 0 r4(보더색 #21262D 유지)
    ///  ③ 마커/기능 핀 — [C6-315:236] 주석 착지(주석 행 한정 스캔) + GlassPanelFill/GlassRadius 코드 착지
    ///     + 기능 핀 무수정 증명: WinW 1060f/WinH 660f/RefreshMs 250L · "⚒ 제작하기"·"📜 전체 레시피" · left width 420f ·
    ///     StyleButton GitHubDark.Accent(#58A6FF) 잔존 · RecipeButton #21262D(GitHubDark.PanelSub) 잔존(버튼/행 불투명 유지 — V6 어휘).
    /// 어서션 단위 규약: StyleLength(.value.value 이중) / StyleFloat(.value 단일) / 색 비교는 4성분 Within(0.002f) /
    /// IStyle 4면 개별 속성 / 프라이빗 ctor는 리플렉션 인스턴스화(TerritoryInfoPopupFigma315Tests 선례) /
    /// 라인스캔은 주석 행 제외 실제 코드 라인만 필터하는 CodeLines 헬퍼로 수행(주석 행 매칭 오탐 차단). UnityEngine.Debug만 사용.
    /// 실행 판정은 QA 서브에이전트 증거로 확정(구현 서브에이전트는 Unity 배치를 실행하지 않음).
    /// </summary>
    public class CraftingFigma315Tests
    {
        private const string SrcPath = "Assets/Scripts/UI/Toolkit/CraftingWindowUTK.cs";
        private const string Marker = "[C6-315:236] 창 크롬 글래스 전환 (251차 C6) — 시맨틱색·기능 무수정";

        // ── Figma 315:236 진실치 색 상수 ──
        private static readonly Color BodyFill   = new Color(0x16 / 255f, 0x1B / 255f, 0x22 / 255f, 0xB3 / 255f);   // #161B22@0.702 본체 글래스 — 공용 GlassPanelFill
        private static readonly Color ChromeSub  = new Color(0x1C / 255f, 0x23 / 255f, 0x2C / 255f, 0xB3 / 255f);   // #1C232C@0.702 타이틀바/닫기버튼 — 창 로컬 칩
        private static readonly Color FluentEdge = new Color(0x30 / 255f, 0x36 / 255f, 0x3D / 255f, 0x80 / 255f);   // #30363D@0.502 — 공용 GlassPanelStroke
        private static readonly Color BtnRowBg   = new Color(0x21 / 255f, 0x26 / 255f, 0x2D / 255f, 1f);            // #21262D 불투명 — CloseButton 보더색/레시피행 배경 유지

        private CraftingWindowUTK _win;

        [SetUp]
        public void SetUp()
        {
            // 프라이빗 매개변수 없는 생성자 — 선례(TerritoryInfoPopupFigma315Tests)와 동일: 싱글턴 정적 상태 오염 없이 순수 트리 구성.
            // 안전성 실측(부모 확인): ctor의 RefreshRecipeData/RefreshDisplay는 빈 DB에서 null-safe —
            //   _allRecipes 비면 "아직 발견한 레시피가 없습니다" 라벨, _selected null이면 "—" 플레이스홀더,
            //   푸터 CraftPresetManager.Instance?.GetFavorites().Count ?? 0 null조건부, HerbComboDatabase._combos 필드 초기화자.
            _win = (CraftingWindowUTK)typeof(CraftingWindowUTK)
                .GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null, System.Type.EmptyTypes, null)
                .Invoke(null);
        }

        [TearDown]
        public void TearDown()
        {
            if (_win != null) _win.Hide();   // 미표시 인스턴스 — StopRefreshLoop null 가드로 no-op 안전
        }

        private static string Src() => System.IO.File.ReadAllText(SrcPath);

        private static void AssertColor(Color expected, Color actual, string message)
        {
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(0.002f), message + " (r)");
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(0.002f), message + " (g)");
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(0.002f), message + " (b)");
            Assert.That(actual.a, Is.EqualTo(expected.a).Within(0.002f), message + " (a)");
        }

        // ── ① 본체 글래스 — 1060×660 · #161B22@0.702 · r14.4(4면) · 보더 1.2 #30363D@0.502(4면) [315:236] ──
        [Test]
        public void T1_Body_GlassChrome_Tokens()
        {
            Assert.That(_win.style.width.value.value, Is.EqualTo(1060f).Within(0.001f), "[315:236] 본체 1060.");
            Assert.That(_win.style.height.value.value, Is.EqualTo(660f).Within(0.001f), "[315:236] 본체 660.");
            AssertColor(BodyFill, _win.style.backgroundColor.value, "[315:236] 본체 fill #161B22@0.702 — UTKTheme.GlassPanelFill 경유.");

            Assert.That(_win.style.borderTopLeftRadius.value.value, Is.EqualTo(14.4f).Within(0.001f), "[315:236] 본체 r14.4 — 좌상(UTKTheme.GlassRadius).");
            Assert.That(_win.style.borderTopRightRadius.value.value, Is.EqualTo(14.4f).Within(0.001f), "[315:236] 본체 r14.4 — 우상.");
            Assert.That(_win.style.borderBottomLeftRadius.value.value, Is.EqualTo(14.4f).Within(0.001f), "[315:236] 본체 r14.4 — 좌하.");
            Assert.That(_win.style.borderBottomRightRadius.value.value, Is.EqualTo(14.4f).Within(0.001f), "[315:236] 본체 r14.4 — 우하.");

            Assert.That(_win.style.borderTopWidth.value, Is.EqualTo(1.2f).Within(0.001f), "[315:236] 본체 보더 두께 1.2 — 상면(UTKTheme.GlassStrokeWidth).");
            Assert.That(_win.style.borderBottomWidth.value, Is.EqualTo(1.2f).Within(0.001f), "[315:236] 본체 보더 두께 1.2 — 하면.");
            Assert.That(_win.style.borderLeftWidth.value, Is.EqualTo(1.2f).Within(0.001f), "[315:236] 본체 보더 두께 1.2 — 좌면.");
            Assert.That(_win.style.borderRightWidth.value, Is.EqualTo(1.2f).Within(0.001f), "[315:236] 본체 보더 두께 1.2 — 우면.");
            AssertColor(FluentEdge, _win.style.borderTopColor.value, "[315:236] 본체 보더 #30363D@0.502 — 상면.");
            AssertColor(FluentEdge, _win.style.borderBottomColor.value, "[315:236] 본체 보더 #30363D@0.502 — 하면.");
            AssertColor(FluentEdge, _win.style.borderLeftColor.value, "[315:236] 본체 보더 #30363D@0.502 — 좌면.");
            AssertColor(FluentEdge, _win.style.borderRightColor.value, "[315:236] 본체 보더 #30363D@0.502 — 우면.");
        }

        // ── ② 타이틀바 #1C232C@0.702 + 하단 보더 1 #30363D@0.502 · CloseButton #1C232C@0.702 보더 0 r4(보더색 유지) [315:236] ──
        [Test]
        public void T2_TitleBar_Close_ChromeSub()
        {
            var titleBar = _win.Q("TitleBar");
            Assert.That(titleBar, Is.Not.Null, "표준 크롬 타이틀바 존재(UTKWindowBase name=TitleBar).");
            AssertColor(ChromeSub, titleBar.style.backgroundColor.value, "[315:237] TitleBar fill #1C232C@0.702 — 창 로컬 알파 칩.");
            Assert.That(titleBar.style.borderTopLeftRadius.value.value, Is.EqualTo(8f).Within(0.001f), "[315:236] TitleBar 상단 코너 r8 유지 — 좌상(창 클리핑 정합).");
            Assert.That(titleBar.style.borderTopRightRadius.value.value, Is.EqualTo(8f).Within(0.001f), "[315:236] TitleBar 상단 코너 r8 유지 — 우상.");
            Assert.That(titleBar.style.borderBottomWidth.value, Is.EqualTo(1f).Within(0.001f), "[315:238] TitleDivider 경계선 1px — borderBottomWidth 유지.");
            AssertColor(FluentEdge, titleBar.style.borderBottomColor.value, "[315:238] TitleDivider #30363D@0.502 — borderBottomColor UTKTheme.GlassPanelStroke 경유.");

            var closeBtn = _win.Q<Button>("CloseButton");
            Assert.That(closeBtn, Is.Not.Null, "CloseButton 존재(UTKWindowBase name=CloseButton).");
            AssertColor(ChromeSub, closeBtn.style.backgroundColor.value, "[315:239] CloseButton fill #1C232C@0.702 — 창 로컬 알파 칩.");
            Assert.That(closeBtn.style.borderTopWidth.value, Is.EqualTo(0f).Within(0.001f), "[315:239] CloseButton 보더 0 유지 — 상면.");
            Assert.That(closeBtn.style.borderBottomWidth.value, Is.EqualTo(0f).Within(0.001f), "[315:239] CloseButton 보더 0 유지 — 하면.");
            Assert.That(closeBtn.style.borderLeftWidth.value, Is.EqualTo(0f).Within(0.001f), "[315:239] CloseButton 보더 0 유지 — 좌면.");
            Assert.That(closeBtn.style.borderRightWidth.value, Is.EqualTo(0f).Within(0.001f), "[315:239] CloseButton 보더 0 유지 — 우면.");
            AssertColor(BtnRowBg, closeBtn.style.borderTopColor.value, "[315:239] CloseButton 보더색 #21262D 유지 — 상면.");
            AssertColor(BtnRowBg, closeBtn.style.borderBottomColor.value, "[315:239] CloseButton 보더색 유지 — 하면.");
            AssertColor(BtnRowBg, closeBtn.style.borderLeftColor.value, "[315:239] CloseButton 보더색 유지 — 좌면.");
            AssertColor(BtnRowBg, closeBtn.style.borderRightColor.value, "[315:239] CloseButton 보더색 유지 — 우면.");
            Assert.That(closeBtn.style.borderTopLeftRadius.value.value, Is.EqualTo(4f).Within(0.001f), "[315:239] CloseButton r4 유지 — 좌상.");
            Assert.That(closeBtn.style.borderTopRightRadius.value.value, Is.EqualTo(4f).Within(0.001f), "[315:239] CloseButton r4 유지 — 우상.");
            Assert.That(closeBtn.style.borderBottomLeftRadius.value.value, Is.EqualTo(4f).Within(0.001f), "[315:239] CloseButton r4 유지 — 좌하.");
            Assert.That(closeBtn.style.borderBottomRightRadius.value.value, Is.EqualTo(4f).Within(0.001f), "[315:239] CloseButton r4 유지 — 우하.");
        }

        // ── ③ 마커 주석 착지 + 글래스 토큰 코드 착지 + 기능 핀 무수정 증명 (소스 라인스캔) ──
        [Test]
        public void T3_Marker_And_FunctionPins()
        {
            string src = Src();

            // 마커 주석 존재 — 주석 행 한정 스캔(코드 문자열 리터럴 오탐 방지).
            int markerHits = 0;
            foreach (var line in src.Split('\n'))
            {
                var t = line.TrimStart();
                if (t.StartsWith("//", System.StringComparison.Ordinal) && t.Contains(Marker))
                    markerHits++;
            }
            Assert.That(markerHits, Is.GreaterThanOrEqualTo(1),
                "[C6-315:236] 마커 주석 착지(변경 지점마다) — 주석 행 한정 스캔.");

            // 신값 코드 착지 — 주석 행 제외 후 실제 코드 라인에서 확인(CodeLines).
            Assert.That(CodeLines(src, l => l.Contains("UTKTheme.GlassPanelFill")), Is.Not.Empty,
                "[315:236] 본체 fill UTKTheme.GlassPanelFill 경유 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("UTKTheme.GlassRadius")), Is.Not.Empty,
                "[315:236] 본체 r14.4 UTKTheme.GlassRadius 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("UTKTheme.GlassStrokeWidth")), Is.Not.Empty,
                "[315:236] 본체 보더 1.2 UTKTheme.GlassStrokeWidth 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("UTKTheme.GlassPanelStroke")), Is.Not.Empty,
                "[315:236] Edge UTKTheme.GlassPanelStroke 경유 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("new Color32(0x1C, 0x23, 0x2C, 0xB3)")), Is.Not.Empty,
                "[315:237/239] ChromeSub 알파 0.702 칩 코드 착지.");

            // 기능 핀 무수정 증명 — 설정/문구/레이아웃/버튼·행 토큰 전부 원본 유지(기능 로직 diff 비접촉).
            Assert.That(CodeLines(src, l => l.Contains("private const float WinW = 1060f;")).Count(), Is.EqualTo(1),
                "[기능핀] WinW 1060f 상수 생존.");
            Assert.That(CodeLines(src, l => l.Contains("private const float WinH = 660f;")).Count(), Is.EqualTo(1),
                "[기능핀] WinH 660f 상수 생존.");
            Assert.That(CodeLines(src, l => l.Contains("private const long RefreshMs = 250L;")).Count(), Is.EqualTo(1),
                "[기능핀] RefreshMs 250L 폴링 상수 생존.");
            Assert.That(CodeLines(src, l => l.Contains("UTKButton.Create(\"⚒ 제작하기\"")).Count(), Is.EqualTo(1),
                "[기능핀] 제작 버튼 문구 생존.");
            Assert.That(CodeLines(src, l => l.Contains("MkTabChip(\"📜 전체 레시피\"")).Count(), Is.EqualTo(1),
                "[기능핀] 전체 레시피 버튼 문구 생존(255차 MkTabChip 경유 — 문구 유지).");
            Assert.That(CodeLines(src, l => l.Contains("left.style.width = 420f;")).Count(), Is.EqualTo(1),
                "[기능핀] 좌측 레시피 북 폭 420f 생존.");
            Assert.That(CodeLines(src, l => l.Contains("baseBg = GitHubDark.Accent; hoverBg = Hex(0x79C0FF);")).Count(), Is.EqualTo(1),
                "[기능핀] StyleButton GitHubDark.Accent(#58A6FF) 잔존 — 버튼 불투명 유지(V6 어휘).");
            Assert.That(CodeLines(src, l => l.Contains("public static readonly Color PanelSub = Hex(0x21262D);")).Count(), Is.EqualTo(1),
                "[기능핀] GitHubDark.PanelSub(#21262D) 정의 유지 — 버튼/행 담당 토큰.");
            Assert.That(CodeLines(src, l => l.Contains("Root.style.backgroundColor = GitHubDark.PanelSub;")).Count(), Is.EqualTo(1),
                "[기능핀] RecipeButton 행 배경 #21262D 잔존 — ctor 초기 배치.");
            Assert.That(CodeLines(src, l => l.Contains("Root.style.backgroundColor = new StyleColor(GitHubDark.PanelSub);")).Count(), Is.EqualTo(1),
                "[기능핀] RecipeButton 행 배경 #21262D 잔존 — 선택 해제 복귀 경로.");
        }

        // [Figma124/SoldierInteract314/TerritoryInfo315 선례] 라인 스캔 — 주석 행 제거 후 실제 코드 라인만 필터(낱 토큰 금지 어서션의 주석 리터럴 오탐 차단).
        private static System.Collections.Generic.IEnumerable<string> CodeLines(string source, System.Func<string, bool> predicate)
        {
            return source.Split('\n')
                .Select(l => l.TrimStart())
                .Where(l => !l.StartsWith("//", System.StringComparison.Ordinal) && !l.StartsWith("///", System.StringComparison.Ordinal) && predicate(l));
        }
    }
}
