using System.Linq;
using System.Reflection;
using NUnit.Framework;
using ProjectName.UI.Toolkit;
using UnityEngine;
using UnityEngine.UIElements;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [251차 C5 Figma 315:191] EncyclopediaWindowUTK 도감 창(900×620) — 글래스 크롬 오버라이드 계약 핀.
    /// 단일 소스: Figma 프레임 315:191 "도감"(900×620) — docs/figma_gap_251/creation-log.md §315:191 진실치.
    ///  ① 본체 크롬 — fill #161B22@0.702(UTKTheme.GlassPanelFill) · r14.4(4면, UTKTheme.GlassRadius) · 보더 1.2 #30363D@0.502(UTKTheme.GlassPanelStroke)
    ///  ② 타이틀바/닫기 — TitleBar #1C232C@0.702(창 로컬 칩) + 하단 보더 1 #30363D@0.502 · CloseButton #1C232C@0.702 보더 0 r4
    ///  ③ 기존 스타일 무수정 — OverallCard/탭/셀 배경(#21262D·#161B22·#0B0E14)/셀 스트로크(#2E343D)/시맨틱색(Gold/TextMain/TextSub) Figma 정합 유지
    ///  ④ 기능 핀 — WinW 900f/WinH 620f · TAB_NAMES 8종(약초/몬스터/요리/약물/영주/영지/문서/업적) · RefreshMs 400L · EntryCellW 120f/EntryCellH 48f · ApplyGlassChrome 호출 (라인스캔 CodeLines 패턴)
    ///  ⑤ 마커 — [C5-315:191] 주석 착지(주석 행 한정 스캔) + 신값 코드 착지.
    /// 어서션 단위 규약: StyleLength(.value.value 이중) / StyleFloat(.value 단일) / 색 비교는 4성분 Within(0.002f) / foreach만 /
    /// IStyle 4면 개별 속성 / 프라이빗 ctor는 리플렉션 인스턴스화(TerritoryInfoPopupFigma315Tests 선례 — UTKWindowBase 상속 동일 조건,
    /// ctor는 순수 트리 구성만 하고 EncyclopediaManager 접근 없음) / 라벨 술어는 Query&lt;Label&gt;().Where(...).ToList().FirstOrDefault().
    /// UnityEngine.Debug만 사용. 라인스캔은 코드 행만 필터하는 CodeLines 헬퍼로 수행(주석 행 매칭 오탐 차단).
    /// 실행 판정은 QA 서브에이전트 증거로 확정(구현 서브에이전트는 Unity 배치를 실행하지 않음).
    /// </summary>
    public class EncyclopediaFigma315Tests
    {
        private const string SrcPath = "Assets/Scripts/UI/Toolkit/EncyclopediaWindowUTK.cs";
        private const string Marker = "[C5-315:191] 글래스 크롬 오버라이드 신설 (251차 C5) — 시맨틱색·기능 무수정";

        // ── Figma 315:191 진실치 색 상수 ──
        private static readonly Color BodyFill   = new Color(0x16 / 255f, 0x1B / 255f, 0x22 / 255f, 0xB3 / 255f);   // #161B22@0.702 본체 글래스 — 공용 GlassPanelFill
        private static readonly Color ChromeSub  = new Color(0x1C / 255f, 0x23 / 255f, 0x2C / 255f, 0xB3 / 255f);   // #1C232C@0.702 타이틀바/닫기버튼 — 창 로컬 칩
        private static readonly Color FluentEdge = new Color(0x30 / 255f, 0x36 / 255f, 0x3D / 255f, 0x80 / 255f);   // #30363D@0.502 — 공용 GlassPanelStroke

        private EncyclopediaWindowUTK _win;

        [SetUp]
        public void SetUp()
        {
            // 프라이빗 매개변수 없는 생성자 — 선례(TerritoryInfoPopupFigma315Tests)와 동일 조건: 싱글턴 정적 상태 오염 없이 순수 트리 구성.
            // UTKWindowBase 표준 크롬(TitleBar/CloseButton)은 Standard 경로 기본 생성. ctor는 EncyclopediaManager 접근 없음(RefreshDisplay는 Show 경유).
            _win = (EncyclopediaWindowUTK)typeof(EncyclopediaWindowUTK)
                .GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null, System.Type.EmptyTypes, null)
                .Invoke(null);
        }

        [TearDown]
        public void TearDown()
        {
            if (_win != null) _win.Hide();   // 미표시 인스턴스 — Hide는 !_isOpen no-op 가드
        }

        private static string Src() => System.IO.File.ReadAllText(SrcPath);

        private static void AssertColor(Color expected, Color actual, string message)
        {
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(0.002f), message + " (r)");
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(0.002f), message + " (g)");
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(0.002f), message + " (b)");
            Assert.That(actual.a, Is.EqualTo(expected.a).Within(0.002f), message + " (a)");
        }

        // ── ① 본체 글래스 — 900×620 · #161B22@0.702 · r14.4(4면) · 보더 1.2 #30363D@0.502(4면) [315:191] ──
        [Test]
        public void T1_Body_GlassChrome_Tokens()
        {
            Assert.That(_win.style.width.value.value, Is.EqualTo(900f).Within(0.001f), "[315:191] 본체 900.");
            Assert.That(_win.style.height.value.value, Is.EqualTo(620f).Within(0.001f), "[315:191] 본체 620.");
            AssertColor(BodyFill, _win.style.backgroundColor.value, "[315:191] 본체 fill #161B22@0.702 — UTKTheme.GlassPanelFill 경유.");

            Assert.That(_win.style.borderTopLeftRadius.value.value, Is.EqualTo(14.4f).Within(0.001f), "[315:191] 본체 r14.4 — 좌상(UTKTheme.GlassRadius).");
            Assert.That(_win.style.borderTopRightRadius.value.value, Is.EqualTo(14.4f).Within(0.001f), "[315:191] 본체 r14.4 — 우상.");
            Assert.That(_win.style.borderBottomLeftRadius.value.value, Is.EqualTo(14.4f).Within(0.001f), "[315:191] 본체 r14.4 — 좌하.");
            Assert.That(_win.style.borderBottomRightRadius.value.value, Is.EqualTo(14.4f).Within(0.001f), "[315:191] 본체 r14.4 — 우하.");

            Assert.That(_win.style.borderTopWidth.value, Is.EqualTo(1.2f).Within(0.001f), "[315:191] 본체 보더 두께 1.2 — 상면(UTKTheme.GlassStrokeWidth).");
            Assert.That(_win.style.borderBottomWidth.value, Is.EqualTo(1.2f).Within(0.001f), "[315:191] 본체 보더 두께 1.2 — 하면.");
            Assert.That(_win.style.borderLeftWidth.value, Is.EqualTo(1.2f).Within(0.001f), "[315:191] 본체 보더 두께 1.2 — 좌면.");
            Assert.That(_win.style.borderRightWidth.value, Is.EqualTo(1.2f).Within(0.001f), "[315:191] 본체 보더 두께 1.2 — 우면.");
            AssertColor(FluentEdge, _win.style.borderTopColor.value, "[315:191] 본체 보더 #30363D@0.502 — 상면.");
            AssertColor(FluentEdge, _win.style.borderBottomColor.value, "[315:191] 본체 보더 #30363D@0.502 — 하면.");
            AssertColor(FluentEdge, _win.style.borderLeftColor.value, "[315:191] 본체 보더 #30363D@0.502 — 좌면.");
            AssertColor(FluentEdge, _win.style.borderRightColor.value, "[315:191] 본체 보더 #30363D@0.502 — 우면.");
        }

        // ── ② 타이틀바 #1C232C@0.702 + 하단 보더 1 #30363D@0.502 · CloseButton #1C232C@0.702 보더 0 r4 ──
        [Test]
        public void T2_TitleBar_Close_ChromeSub()
        {
            var titleBar = _win.Q("TitleBar");
            Assert.That(titleBar, Is.Not.Null, "표준 크롬 타이틀바 존재(UTKWindowBase name=TitleBar).");
            AssertColor(ChromeSub, titleBar.style.backgroundColor.value, "[315:191] TitleBar fill #1C232C@0.702 — 창 로컬 알파 칩.");
            Assert.That(titleBar.style.borderBottomWidth.value, Is.EqualTo(1f).Within(0.001f), "[315:191] TitleBar 하단 보더 1.");
            AssertColor(FluentEdge, titleBar.style.borderBottomColor.value, "[315:191] TitleBar 하단 보더 #30363D@0.502 — Edge 경유.");

            var closeBtn = _win.Q<Button>("CloseButton");
            Assert.That(closeBtn, Is.Not.Null, "CloseButton 존재(UTKWindowBase name=CloseButton).");
            AssertColor(ChromeSub, closeBtn.style.backgroundColor.value, "[315:191] CloseButton fill #1C232C@0.702 — 창 로컬 알파 칩.");
            Assert.That(closeBtn.style.borderTopWidth.value, Is.EqualTo(0f).Within(0.001f), "[315:191] CloseButton 보더 0 — 상면.");
            Assert.That(closeBtn.style.borderBottomWidth.value, Is.EqualTo(0f).Within(0.001f), "[315:191] CloseButton 보더 0 — 하면.");
            Assert.That(closeBtn.style.borderLeftWidth.value, Is.EqualTo(0f).Within(0.001f), "[315:191] CloseButton 보더 0 — 좌면.");
            Assert.That(closeBtn.style.borderRightWidth.value, Is.EqualTo(0f).Within(0.001f), "[315:191] CloseButton 보더 0 — 우면.");
            AssertColor(ChromeSub, closeBtn.style.borderTopColor.value, "[315:191] CloseButton 보더색 #1C232C@0.702 — 상면.");
            AssertColor(ChromeSub, closeBtn.style.borderBottomColor.value, "[315:191] CloseButton 보더색 — 하면.");
            AssertColor(ChromeSub, closeBtn.style.borderLeftColor.value, "[315:191] CloseButton 보더색 — 좌면.");
            AssertColor(ChromeSub, closeBtn.style.borderRightColor.value, "[315:191] CloseButton 보더색 — 우면.");
            Assert.That(closeBtn.style.borderTopLeftRadius.value.value, Is.EqualTo(4f).Within(0.001f), "[315:191] CloseButton r4 — 좌상.");
            Assert.That(closeBtn.style.borderTopRightRadius.value.value, Is.EqualTo(4f).Within(0.001f), "[315:191] CloseButton r4 — 우상.");
            Assert.That(closeBtn.style.borderBottomLeftRadius.value.value, Is.EqualTo(4f).Within(0.001f), "[315:191] CloseButton r4 — 좌하.");
            Assert.That(closeBtn.style.borderBottomRightRadius.value.value, Is.EqualTo(4f).Within(0.001f), "[315:191] CloseButton r4 — 우하.");
        }

        // ── ③ 마커 주석 착지 + 신값 코드 착지 + 기능 핀(기존 기능 상수 무수정 생존 증명) ──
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
                "[C5-315:191] 마커 주석 착지(파일 헤더 + GlassChrome 섹션) — 주석 행 한정 스캔.");

            // 신값 코드 착지 — 주석 행 제외 후 실제 코드 라인에서 확인(CodeLines).
            Assert.That(CodeLines(src, l => l.Contains("UTKTheme.GlassPanelFill")), Is.Not.Empty,
                "[315:191] 본체 fill UTKTheme.GlassPanelFill 경유 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("new Color32(0x1C, 0x23, 0x2C, 0xB3)")), Is.Not.Empty,
                "[315:191] ChromeSub 알파 0.702 칩 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("UTKTheme.GlassPanelStroke")), Is.Not.Empty,
                "[315:191] Edge UTKTheme.GlassPanelStroke 경유 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("UTKTheme.GlassRadius")), Is.Not.Empty,
                "[315:191] 본체 r14.4 UTKTheme.GlassRadius 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("UTKTheme.GlassStrokeWidth")), Is.Not.Empty,
                "[315:191] 본체 보더 1.2 UTKTheme.GlassStrokeWidth 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("ApplyGlassChrome();")), Is.Not.Empty,
                "[C5-315:191] ApplyGlassChrome 호출 코드 착지(ctor 마지막부).");

            // 기능 핀 — 기존 기능 상수 무수정 생존(시각 크롬 오버라이드가 기능 diff에 접촉하지 않았음의 증명).
            Assert.That(CodeLines(src, l => l.Contains("WinW = 900f")), Is.Not.Empty,
                "[기능핀] WinW 900f 상수 생존.");
            Assert.That(CodeLines(src, l => l.Contains("WinH = 620f")), Is.Not.Empty,
                "[기능핀] WinH 620f 상수 생존.");
            Assert.That(CodeLines(src, l => l.Contains("\"약초\"") && l.Contains("\"몬스터\"") && l.Contains("\"요리\"") && l.Contains("\"약물\"") && l.Contains("\"영주\"") && l.Contains("\"영지\"") && l.Contains("\"문서\"") && l.Contains("\"업적\"")), Is.Not.Empty,
                "[기능핀] TAB_NAMES 8종(약초/몬스터/요리/약물/영주/영지/문서/업적) 생존.");
            Assert.That(CodeLines(src, l => l.Contains("RefreshMs = 400L")), Is.Not.Empty,
                "[기능핀] RefreshMs 400L 폴링 상수 생존.");
            Assert.That(CodeLines(src, l => l.Contains("EntryCellW = 120f")), Is.Not.Empty,
                "[기능핀] EntryCellW 120f 셀 폭 상수 생존.");
            Assert.That(CodeLines(src, l => l.Contains("EntryCellH = 48f")), Is.Not.Empty,
                "[기능핀] EntryCellH 48f 셀 높이 상수 생존.");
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
