using System.Linq;
using System.Reflection;
using NUnit.Framework;
using ProjectName.UI.Toolkit;
using UnityEngine;
using UnityEngine.UIElements;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [251차 C4 Figma 315:155] TerritoryInfoPopupUTK 영지 상세 정보 창(420×430) — 글래스 크롬 오버라이드 + 카드 스트로크 플루언트 통일 계약 핀.
    /// 단일 소스: Figma 프레임 315:155 "영지 상세 정보"(420×430) — docs/figma_gap_251/creation-log.md §315:155 진실치.
    ///  ① 본체 크롬 — fill #161B22@0.702(UTKTheme.GlassPanelFill) · r14.4(4면, UTKTheme.GlassRadius) · 보더 1.2 #30363D@0.502(UTKTheme.GlassPanelStroke)
    ///  ② 타이틀바/닫기 — TitleBar #1C232C@0.702(창 로컬 칩) + 하단 보더 1 #30363D@0.502 · CloseButton #1C232C@0.702 보더 0 r4
    ///  ③ 카드 스트로크 — MakeCard(TitleCard/행 카드 공용) #2E343D 불투명 → #30363D@0.502 플루언트 토큰 / 카드 배경(#161B22/#21262D 불투명) 유지
    ///  ④ 행 구성 핀 — 8행 라벨(국가/난이도/소유주/병사/영주/지병/상태/재화) + MakeTitle 카드 + 닫기 Danger (라인스캔 CodeLines 패턴)
    ///  ⑤ 마커 — [C4-315:155] 주석 착지(주석 행 한정 스캔) + 신값 코드 착지 + 액션바 구분선 구값 잔존 1행(기능 로직 비접촉 증명).
    /// 어서션 단위 규약: StyleLength(.value.value 이중) / StyleFloat(.value 단일) / StyleEnum 비교 금지(resolvedStyle) /
    /// 색 비교는 4성분 Within(0.002f) / foreach만 / IStyle 4면 개별 속성 / 프라이빗 ctor는 리플렉션 인스턴스화(InvadedLordDialogueFigma315Tests 선례) /
    /// 라벨 술어는 Query&lt;Label&gt;().Where(...).ToList().FirstOrDefault(). UnityEngine.Debug만 사용.
    /// 실행 판정은 QA 서브에이전트 증거로 확정(구현 서브에이전트는 Unity 배치를 실행하지 않음).
    /// </summary>
    public class TerritoryInfoPopupFigma315Tests
    {
        private const string SrcPath = "Assets/Scripts/UI/Toolkit/TerritoryInfoPopupUTK.cs";
        private const string Marker = "[C4-315:155] 글래스 크롬 오버라이드 신설 + 카드 스트로크 플루언트 통일 (251차 C4) — 시맨틱색·기능 무수정";

        // ── Figma 315:155 진실치 색 상수 ──
        private static readonly Color BodyFill    = new Color(0x16 / 255f, 0x1B / 255f, 0x22 / 255f, 0xB3 / 255f);   // #161B22@0.702 본체 글래스 — 공용 GlassPanelFill
        private static readonly Color ChromeSub   = new Color(0x1C / 255f, 0x23 / 255f, 0x2C / 255f, 0xB3 / 255f);   // #1C232C@0.702 타이틀바/닫기버튼 — 창 로컬 칩
        private static readonly Color FluentEdge  = new Color(0x30 / 255f, 0x36 / 255f, 0x3D / 255f, 0x80 / 255f);   // #30363D@0.502 — 공용 GlassPanelStroke
        private static readonly Color TitleCardBg = new Color(0x16 / 255f, 0x1B / 255f, 0x22 / 255f, 1f);            // #161B22 불투명 — TitleCard 배경 유지
        private static readonly Color RowCardBg   = new Color(0x21 / 255f, 0x26 / 255f, 0x2D / 255f, 1f);            // #21262D 불투명 — 행 카드 배경 유지

        private TerritoryInfoPopupUTK _win;

        [SetUp]
        public void SetUp()
        {
            // 프라이빗 매개변수 없는 생성자 — 선례(싱글턴 정적 상태 오염 없이 순수 트리 구성). ctor는 DB 접근 없음(RefreshRows는 Show 경유).
            _win = (TerritoryInfoPopupUTK)typeof(TerritoryInfoPopupUTK)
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

        // ── ① 본체 글래스 — 420×430 · #161B22@0.702 · r14.4(4면) · 보더 1.2 #30363D@0.502 [315:155] ──
        [Test]
        public void T1_Body_GlassChrome_Tokens()
        {
            Assert.That(_win.style.width.value.value, Is.EqualTo(420f).Within(0.001f), "[315:155] 본체 420.");
            Assert.That(_win.style.height.value.value, Is.EqualTo(430f).Within(0.001f), "[315:155] 본체 430.");
            AssertColor(BodyFill, _win.style.backgroundColor.value, "[315:155] 본체 fill #161B22@0.702 — UTKTheme.GlassPanelFill 경유.");

            Assert.That(_win.style.borderTopLeftRadius.value.value, Is.EqualTo(14.4f).Within(0.001f), "[315:155] 본체 r14.4 — 좌상(UTKTheme.GlassRadius).");
            Assert.That(_win.style.borderTopRightRadius.value.value, Is.EqualTo(14.4f).Within(0.001f), "[315:155] 본체 r14.4 — 우상.");
            Assert.That(_win.style.borderBottomLeftRadius.value.value, Is.EqualTo(14.4f).Within(0.001f), "[315:155] 본체 r14.4 — 좌하.");
            Assert.That(_win.style.borderBottomRightRadius.value.value, Is.EqualTo(14.4f).Within(0.001f), "[315:155] 본체 r14.4 — 우하.");

            Assert.That(_win.style.borderTopWidth.value, Is.EqualTo(1.2f).Within(0.001f), "[315:155] 본체 보더 두께 1.2 — 상면.");
            Assert.That(_win.style.borderBottomWidth.value, Is.EqualTo(1.2f).Within(0.001f), "[315:155] 본체 보더 두께 1.2 — 하면.");
            Assert.That(_win.style.borderLeftWidth.value, Is.EqualTo(1.2f).Within(0.001f), "[315:155] 본체 보더 두께 1.2 — 좌면.");
            Assert.That(_win.style.borderRightWidth.value, Is.EqualTo(1.2f).Within(0.001f), "[315:155] 본체 보더 두께 1.2 — 우면.");
            AssertColor(FluentEdge, _win.style.borderTopColor.value, "[315:155] 본체 보더 #30363D@0.502 — 상면.");
            AssertColor(FluentEdge, _win.style.borderBottomColor.value, "[315:155] 본체 보더 #30363D@0.502 — 하면.");
            AssertColor(FluentEdge, _win.style.borderLeftColor.value, "[315:155] 본체 보더 #30363D@0.502 — 좌면.");
            AssertColor(FluentEdge, _win.style.borderRightColor.value, "[315:155] 본체 보더 #30363D@0.502 — 우면.");
        }

        // ── ② 타이틀바 #1C232C@0.702 + 하단 보더 1 #30363D@0.502 · CloseButton #1C232C@0.702 보더 0 r4 [315:156/158] ──
        [Test]
        public void T2_TitleBar_And_CloseButton()
        {
            var titleBar = _win.Q("TitleBar");
            Assert.That(titleBar, Is.Not.Null, "표준 크롬 타이틀바 존재.");
            AssertColor(ChromeSub, titleBar.style.backgroundColor.value, "[315:156] TitleBar fill #1C232C@0.702 — 창 로컬 알파 칩.");
            Assert.That(titleBar.style.borderBottomWidth.value, Is.EqualTo(1f).Within(0.001f), "[315:157] TitleDivider 경계선 1px — borderBottomWidth 경유.");
            AssertColor(FluentEdge, titleBar.style.borderBottomColor.value, "[315:157] TitleDivider #30363D@0.502 — borderBottomColor 경유.");

            var closeBtn = _win.Q<Button>("CloseButton");
            Assert.That(closeBtn, Is.Not.Null, "CloseButton 존재.");
            AssertColor(ChromeSub, closeBtn.style.backgroundColor.value, "[315:158] CloseButton fill #1C232C@0.702 — 창 로컬 알파 칩.");
            Assert.That(closeBtn.style.borderTopWidth.value, Is.EqualTo(0f).Within(0.001f), "[315:158] CloseButton 보더 0 — 상면.");
            Assert.That(closeBtn.style.borderBottomWidth.value, Is.EqualTo(0f).Within(0.001f), "[315:158] CloseButton 보더 0 — 하면.");
            Assert.That(closeBtn.style.borderLeftWidth.value, Is.EqualTo(0f).Within(0.001f), "[315:158] CloseButton 보더 0 — 좌면.");
            Assert.That(closeBtn.style.borderRightWidth.value, Is.EqualTo(0f).Within(0.001f), "[315:158] CloseButton 보더 0 — 우면.");
            Assert.That(closeBtn.style.borderTopLeftRadius.value.value, Is.EqualTo(4f).Within(0.001f), "[315:158] CloseButton r4 — 좌상.");
            Assert.That(closeBtn.style.borderTopRightRadius.value.value, Is.EqualTo(4f).Within(0.001f), "[315:158] CloseButton r4 — 우상.");
            Assert.That(closeBtn.style.borderBottomLeftRadius.value.value, Is.EqualTo(4f).Within(0.001f), "[315:158] CloseButton r4 — 좌하.");
            Assert.That(closeBtn.style.borderBottomRightRadius.value.value, Is.EqualTo(4f).Within(0.001f), "[315:158] CloseButton r4 — 우하.");
        }

        // ── ③ 카드 스트로크 — MakeCard(TitleCard/행 카드 공용) #30363D@0.502 · 카드 배경 불투명 유지 [315:159~167] ──
        [Test]
        public void T3_CardStroke_FluentToken_BackgroundPreserved()
        {
            var makeTitle = typeof(TerritoryInfoPopupUTK).GetMethod("MakeTitle", BindingFlags.Static | BindingFlags.NonPublic);
            var makeRow = typeof(TerritoryInfoPopupUTK).GetMethod("MakeRow", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(makeTitle, Is.Not.Null, "private static MakeTitle 존재 — 리플렉션 경로 유지.");
            Assert.That(makeRow, Is.Not.Null, "private static MakeRow 존재 — 리플렉션 경로 유지.");

            var titleCard = (VisualElement)makeTitle.Invoke(null, new object[] { "테스트" });
            var rowCard = (VisualElement)makeRow.Invoke(null, new object[] { "국가:", "테스트" });
            Assert.That(titleCard, Is.Not.Null, "TitleCard 생성.");
            Assert.That(rowCard, Is.Not.Null, "행 카드 생성.");
            Assert.That(titleCard.name, Is.EqualTo("TerrInfoHeaderCard"), "TitleCard 이름 핀.");
            Assert.That(rowCard.name, Is.EqualTo("TerrInfoRowCard"), "행 카드 이름 핀.");

            // 스트로크 — 4면 #30363D@0.502 (구 #2E343D 불투명 폐기)
            AssertColor(FluentEdge, titleCard.style.borderTopColor.value, "[315:159] TitleCard 스트로크 #30363D@0.502 — 상면.");
            AssertColor(FluentEdge, titleCard.style.borderBottomColor.value, "[315:159] TitleCard 스트로크 — 하면.");
            AssertColor(FluentEdge, titleCard.style.borderLeftColor.value, "[315:159] TitleCard 스트로크 — 좌면.");
            AssertColor(FluentEdge, titleCard.style.borderRightColor.value, "[315:159] TitleCard 스트로크 — 우면.");
            AssertColor(FluentEdge, rowCard.style.borderTopColor.value, "[315:160~167] 행 카드 스트로크 #30363D@0.502 — 상면.");
            AssertColor(FluentEdge, rowCard.style.borderBottomColor.value, "[315:160~167] 행 카드 스트로크 — 하면.");
            AssertColor(FluentEdge, rowCard.style.borderLeftColor.value, "[315:160~167] 행 카드 스트로크 — 좌면.");
            AssertColor(FluentEdge, rowCard.style.borderRightColor.value, "[315:160~167] 행 카드 스트로크 — 우면.");

            // 스트로크 두께 1(4면) + r8 유지
            Assert.That(rowCard.style.borderTopWidth.value, Is.EqualTo(1f).Within(0.001f), "행 카드 스트로크 두께 1 — 상면.");
            Assert.That(rowCard.style.borderBottomWidth.value, Is.EqualTo(1f).Within(0.001f), "행 카드 스트로크 두께 1 — 하면.");
            Assert.That(rowCard.style.borderTopLeftRadius.value.value, Is.EqualTo(8f).Within(0.001f), "행 카드 r8 — 좌상.");
            Assert.That(rowCard.style.borderBottomRightRadius.value.value, Is.EqualTo(8f).Within(0.001f), "행 카드 r8 — 우하.");
            Assert.That(titleCard.style.borderTopLeftRadius.value.value, Is.EqualTo(8f).Within(0.001f), "TitleCard r8 — 좌상.");

            // 카드 배경 불투명 유지 계약 (스트로크만 교체)
            AssertColor(TitleCardBg, titleCard.style.backgroundColor.value, "[315:159] TitleCard 배경 #161B22 불투명 유지.");
            AssertColor(RowCardBg, rowCard.style.backgroundColor.value, "[315:160~167] 행 카드 배경 #21262D 불투명 유지.");

            // 행 라벨 폭 핀 — Query&lt;Label&gt;().Where(...).ToList().FirstOrDefault() 규약
            var lab = rowCard.Query<Label>().Where(l => l.text == "국가:").ToList().FirstOrDefault();
            Assert.That(lab, Is.Not.Null, "행 라벨 존재.");
            Assert.That(lab.style.width.value.value, Is.EqualTo(70f).Within(0.001f), "행 라벨 폭 70 유지.");

            // 소스 핀 — MakeCard 스트로크가 공용 토큰 경유
            Assert.That(CodeLines(Src(), l => l.Contains("new StyleColor(UTKTheme.GlassPanelStroke)")), Is.Not.Empty,
                "[C4-315:155] MakeCard 스트로크 UTKTheme.GlassPanelStroke 경유 코드 착지.");
        }

        // ── ④ 행 구성 핀 — 8행 라벨 + MakeTitle 카드 + 닫기 Danger (소스 라인스캔) ──
        [Test]
        public void T4_RowStructure_Pin_SourceLineScan()
        {
            string src = Src();

            // 8행 라벨 — 각 정확히 1회(RefreshRows 행 구성 고정 핀)
            Assert.That(CodeLines(src, l => l.Contains("MakeRow(\"국가:\"")).Count(), Is.EqualTo(1), "[행핀] 국가 행 1회.");
            Assert.That(CodeLines(src, l => l.Contains("MakeRow(\"난이도:\"")).Count(), Is.EqualTo(1), "[행핀] 난이도 행 1회.");
            Assert.That(CodeLines(src, l => l.Contains("MakeRow(\"소유주:\"")).Count(), Is.EqualTo(1), "[행핀] 소유주 행 1회.");
            Assert.That(CodeLines(src, l => l.Contains("MakeRow(\"병사:\"")).Count(), Is.EqualTo(1), "[행핀] 병사 행 1회.");
            Assert.That(CodeLines(src, l => l.Contains("MakeRow(\"영주:\"")).Count(), Is.EqualTo(1), "[행핀] 영주 행 1회.");
            Assert.That(CodeLines(src, l => l.Contains("MakeRow(\"지병:\"")).Count(), Is.EqualTo(1), "[행핀] 지병 행 1회.");
            Assert.That(CodeLines(src, l => l.Contains("MakeRow(\"상태:\"")).Count(), Is.EqualTo(1), "[행핀] 상태 행 1회.");
            Assert.That(CodeLines(src, l => l.Contains("MakeRow(\"재화:\"")).Count(), Is.EqualTo(1), "[행핀] 재화 행 1회.");

            // TitleCard + 닫기 Danger 바인딩
            Assert.That(CodeLines(src, l => l.Contains("_rows.Add(MakeTitle(GetTitle(def)))")), Is.Not.Empty,
                "[행핀] TitleCard(국가접두 제목) 구성 유지.");
            Assert.That(CodeLines(src, l => l.Contains("UTKButton.Create(\"닫기\"") && l.Contains("Variant.Danger")), Is.Not.Empty,
                "[315:169] 닫기 버튼 Danger variant 바인딩 유지.");
        }

        // ── ⑤ 마커 주석 착지 + 신값 코드 착지 + 액션바 구분선 구값 잔존(기능 로직 비접촉 증명) ──
        [Test]
        public void T5_Marker_And_CodeLine_Scan()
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
                "[C4-315:155] 마커 주석 착지(파일 헤더 + GlassChrome 섹션) — 주석 행 한정 스캔.");

            // 신값 코드 착지 — 주석 행 제외 후 실제 코드 라인에서 확인.
            Assert.That(CodeLines(src, l => l.Contains("UTKTheme.GlassPanelFill")), Is.Not.Empty,
                "[315:155] 본체 fill UTKTheme.GlassPanelFill 경유 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("new Color32(0x1C, 0x23, 0x2C, 0xB3)")), Is.Not.Empty,
                "[315:156/158] ChromeSub 알파 0.702 칩 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("UTKTheme.GlassPanelStroke")), Is.Not.Empty,
                "[C4-315:155] Edge/카드 스트로크 UTKTheme.GlassPanelStroke 경유 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("UTKTheme.GlassRadius")), Is.Not.Empty,
                "[315:155] 본체 r14.4 UTKTheme.GlassRadius 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("UTKTheme.GlassStrokeWidth")), Is.Not.Empty,
                "[315:155] 본체 보더 1.2 UTKTheme.GlassStrokeWidth 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("ApplyGlassChrome()")), Is.Not.Empty,
                "[C4-315:155] ApplyGlassChrome 호출/정의 코드 착지.");

            // 기능 로직 비접촉 증명 — 구값 #2E343D는 액션바 구분선(기능 경로) 1행에만 잔존(MakeCard에서는 폐기).
            Assert.That(CodeLines(src, l => l.Contains("new Color32(46, 52, 61, 255)")).Count(), Is.EqualTo(1),
                "[C4-315:155] 구값 #2E343D 잔존 = 액션바 구분선 1행 한정 — 기능 로직 diff 비접촉 증명.");
        }

        // [Figma124/SoldierInteract314 선례] 라인 스캔 — 주석 행 제거 후 실제 코드 라인만 필터(낱 토큰 금지 어서션의 주석 리터럴 오탐 차단).
        private static System.Collections.Generic.IEnumerable<string> CodeLines(string source, System.Func<string, bool> predicate)
        {
            return source.Split('\n')
                .Select(l => l.TrimStart())
                .Where(l => !l.StartsWith("//", System.StringComparison.Ordinal) && !l.StartsWith("///", System.StringComparison.Ordinal) && predicate(l));
        }
    }
}
