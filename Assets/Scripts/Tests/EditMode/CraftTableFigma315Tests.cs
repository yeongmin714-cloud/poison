using System.Linq;
using System.Reflection;
using NUnit.Framework;
using ProjectName.UI.Toolkit;
using UnityEngine;
using UnityEngine.UIElements;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [255차 P1-CRAFT Figma 315:236] CraftingWindowUTK 크래프트 테이블 — 분류탭·즐겨찾기·프리셋 저장·부족 강조 배선 계약 핀.
    /// 단일 소스: docs/figma_gap_255/truth-values.md §1 (Figma 프레임 315:236 "🧪 크래프트 테이블" 1060×660).
    ///  ① 분류 탭 3칩 — 144×36 r8, 선택 fill #254665/텍스트 #B9DBFF, 비선택 #171D25/#8B949E, 구분 "|" #30363D(UTKTheme.GlassPanelStroke 경유)
    ///  ② 즐겨찾기 ★ 토글 — ★(선택 #E3B341=GitHubDark.Gold)/☆(비선택 #8B949E=GitHubDark.TextSub), CraftPresetManager 세션 정적 Dictionary 경로 유지(세이브 연동 후속)
    ///  ③ 프리셋 저장 — 안내문 #8B949E + 버튼 124×34 r8 fill #13181F stroke #30363D@0.5 텍스트 #DCE4ED(우측)
    ///  ④ 부족 강조 — 재료 행 587.6×42 r8 fill #13181F stroke #30363D@0.5, 부족 텍스트 #E5AD65 / 충족 #DCE4ED, 헤더 "재료 요구 / 보유" #DCE4ED
    /// 레이아웃 상수 핀 — 1060×660(본체) · 재료 행 42 · 제작하기 160×40 · 프리셋 저장 124×34.
    /// 어서션 규약: StyleLength .value.value 이중 / 색 4성분 Within(0.002f) / 라인스캔은 CodeLines(주석 행 제외) /
    /// 프라이빗 ctor는 리플렉션 인스턴스화(CraftingFigma315Tests 선례) / 프라이빗 필드 접근도 리플렉션. UnityEngine.Debug만 사용.
    /// 실행 판정은 QA 서브에이전트 증거로 확정(구현 서브에이전트는 Unity 배치를 실행하지 않음).
    /// </summary>
    public class CraftTableFigma315Tests
    {
        private const string SrcPath = "Assets/Scripts/UI/Toolkit/CraftingWindowUTK.cs";
        private const string Marker = "[255차 P1-CRAFT]";

        // ── Figma 315:236 진실치 색 상수(truth-values.md §1) ──
        private static readonly Color ChipSelBg   = new Color(0x25 / 255f, 0x46 / 255f, 0x65 / 255f, 1f);   // 선택 칩/제작하기 fill
        private static readonly Color ChipSelText = new Color(0xB9 / 255f, 0xDB / 255f, 0xFF / 255f, 1f);   // 선택 칩/제작하기 텍스트
        private static readonly Color ChipBg      = new Color(0x17 / 255f, 0x1D / 255f, 0x25 / 255f, 1f);   // 비선택 칩 fill
        private static readonly Color RowBg       = new Color(0x13 / 255f, 0x18 / 255f, 0x1F / 255f, 1f);   // 재료 행/프리셋 저장 fill
        private static readonly Color TextBody    = new Color(0xDC / 255f, 0xE4 / 255f, 0xED / 255f, 1f);   // 충족 텍스트/헤더
        private static readonly Color WarnOrange  = new Color(0xE5 / 255f, 0xAD / 255f, 0x65 / 255f, 1f);   // 부족 강조(주황)
        private static readonly Color TextSub     = new Color(0x8B / 255f, 0x94 / 255f, 0x9E / 255f, 1f);   // 비선택 칩 텍스트/안내문
        private static readonly Color Gold        = new Color(0xE3 / 255f, 0xB3 / 255f, 0x41 / 255f, 1f);   // 즐겨찾기 ★
        private static readonly Color FluentEdge  = new Color(0x30 / 255f, 0x36 / 255f, 0x3D / 255f, 0x80 / 255f);   // #30363D@0.502 — GlassPanelStroke

        private CraftingWindowUTK _win;

        [SetUp]
        public void SetUp()
        {
            // 프라이빗 매개변수 없는 생성자 — CraftingFigma315Tests 선례와 동일(빈 DB null-safe 실측 완료).
            _win = (CraftingWindowUTK)typeof(CraftingWindowUTK)
                .GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null, System.Type.EmptyTypes, null)
                .Invoke(null);
        }

        [TearDown]
        public void TearDown()
        {
            if (_win != null) _win.Hide();
        }

        private static string Src() => System.IO.File.ReadAllText(SrcPath);

        // [255차 P1-A 후속] CS0120 수리: static 제거 → 인스턴스 메서드. 61행 _win(인스턴스 필드) 접근 가능,
        // 전 호출부(T1/T4/T5)가 모두 인스턴스 Test 메서드이므로 일관 유지. _win은 인스턴스 필드 그대로.
        private T GetPriv<T>(string fieldName)
        {
            var f = typeof(CraftingWindowUTK).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(f, Is.Not.Null, $"프라이빗 필드 {fieldName} 존재.");
            return (T)f.GetValue(_win);
        }

        private static void AssertColor(Color expected, Color actual, string message)
        {
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(0.002f), message + " (r)");
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(0.002f), message + " (g)");
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(0.002f), message + " (b)");
            Assert.That(actual.a, Is.EqualTo(expected.a).Within(0.002f), message + " (a)");
        }

        // ── ① 분류 탭 3칩 — 초기 상태(전체=선택) 런타임 + 144×36 r8 + 진실치 색 ──
        [Test]
        public void T1_CategoryTabs_ThreeChips_TruthColors()
        {
            var all = GetPriv<Button>("_tabAllBtn");
            var fav = GetPriv<Button>("_tabFavBtn");
            var preset = GetPriv<Button>("_tabPresetBtn");
            Assert.That(all, Is.Not.Null, "전체 레시피 칩 존재.");
            Assert.That(fav, Is.Not.Null, "즐겨찾기 칩 존재.");
            Assert.That(preset, Is.Not.Null, "프리셋 칩 존재.");

            // 144×36 (truth §1 330:59)
            Assert.That(all.style.width.value.value, Is.EqualTo(144f).Within(0.001f), "[315:236] 칩 폭 144.");
            Assert.That(all.style.height.value.value, Is.EqualTo(36f).Within(0.001f), "[315:236] 칩 높이 36.");
            Assert.That(fav.style.width.value.value, Is.EqualTo(144f).Within(0.001f), "[315:236] 칩 폭 144 — 즐겨찾기.");
            Assert.That(preset.style.width.value.value, Is.EqualTo(144f).Within(0.001f), "[315:236] 칩 폭 144 — 프리셋.");

            // r8(4면)
            Assert.That(all.style.borderTopLeftRadius.value.value, Is.EqualTo(8f).Within(0.001f), "[315:236] 칩 r8 — 좌상.");
            Assert.That(all.style.borderTopRightRadius.value.value, Is.EqualTo(8f).Within(0.001f), "[315:236] 칩 r8 — 우상.");
            Assert.That(all.style.borderBottomLeftRadius.value.value, Is.EqualTo(8f).Within(0.001f), "[315:236] 칩 r8 — 좌하.");
            Assert.That(all.style.borderBottomRightRadius.value.value, Is.EqualTo(8f).Within(0.001f), "[315:236] 칩 r8 — 우하.");

            // 초기 선택 상태: 전체=선택(#254665/#B9DBFF), 즐겨찾기·프리셋=비선택(#171D25/#8B949E)
            AssertColor(ChipSelBg, all.style.backgroundColor.value, "[315:236] 전체 칩 선택 fill #254665.");
            AssertColor(ChipSelText, all.style.color.value, "[315:236] 전체 칩 선택 텍스트 #B9DBFF.");
            AssertColor(ChipBg, fav.style.backgroundColor.value, "[315:236] 즐겨찾기 칩 비선택 fill #171D25.");
            AssertColor(TextSub, fav.style.color.value, "[315:236] 즐겨찾기 칩 비선택 텍스트 #8B949E.");
            AssertColor(ChipBg, preset.style.backgroundColor.value, "[315:236] 프리셋 칩 비선택 fill #171D25.");
            AssertColor(TextSub, preset.style.color.value, "[315:236] 프리셋 칩 비선택 텍스트 #8B949E.");

            // 소스핀 — 3칩 팩토리/선택상태 재계산/구분자 #30363D 경유
            string src = Src();
            Assert.That(CodeLines(src, l => l.Contains("MkTabChip(\"📜 전체 레시피\"")), Is.Not.Empty, "[소스핀] 전체 레시피 칩.");
            Assert.That(CodeLines(src, l => l.Contains("MkTabChip(\"📌 즐겨찾기\"")), Is.Not.Empty, "[소스핀] 즐겨찾기 칩.");
            Assert.That(CodeLines(src, l => l.Contains("MkTabChip(\"📂 프리셋\"")), Is.Not.Empty, "[소스핀] 프리셋 칩.");
            Assert.That(CodeLines(src, l => l.Contains("private void RefreshTabChips()")), Is.Not.Empty, "[소스핀] 탭 칩 선택 상태 재계산.");
            Assert.That(CodeLines(src, l => l.Contains("public static readonly Color ChipSelBg   = Hex(0x254665);")), Is.Not.Empty, "[소스핀] ChipSelBg #254665 정의.");
            Assert.That(CodeLines(src, l => l.Contains("public static readonly Color ChipBg      = Hex(0x171D25);")), Is.Not.Empty, "[소스핀] ChipBg #171D25 정의.");
            Assert.That(CodeLines(src, l => l.Contains("sep.style.color = new StyleColor(GlassChrome.Edge);")), Is.Not.Empty, "[소스핀] 구분 \"|\" #30363D(UTKTheme.GlassPanelStroke 경유).");
            Assert.That(CodeLines(src, l => l.Contains("chip.style.width = 144f;")).Count(), Is.EqualTo(1), "[소스핀] 칩 폭 144f 단일 정의.");
            Assert.That(CodeLines(src, l => l.Contains("chip.style.height = 36f;")).Count(), Is.EqualTo(1), "[소스핀] 칩 높이 36f 단일 정의.");
        }

        // ── ② 즐겨찾기 ★ 토글 — Gold/TextSub + 세션 정적(Dictionary) 경로 유지 + 세이브 연동 후속 주석 ──
        [Test]
        public void T2_FavoriteToggle_StarPins_SessionStaticPath()
        {
            string src = Src();

            // 토글 경로 — 기존 CraftPresetManager 유지(무손상 계약)
            Assert.That(CodeLines(src, l => l.Contains("mgr.ToggleFavorite(_entry.resultName);")).Count(), Is.EqualTo(1),
                "[기능핀] 즐겨찾기 토글 CraftPresetManager 경로 생존.");
            Assert.That(CodeLines(src, l => l.Contains("_favBtn.text = isFav ? \"★\" : \"☆\";")).Count(), Is.EqualTo(2),
                "[기능핀] ★/☆ 토글 표기 — 토글/갱신 2경로.");
            Assert.That(CodeLines(src, l => l.Contains("isFav ? GitHubDark.Gold : GitHubDark.TextSub")).Count(), Is.EqualTo(2),
                "[315:236] ★=#E3B341(Gold)/☆=#8B949E(TextSub) — 토글/갱신 2경로.");
            Assert.That(CodeLines(src, l => l.Contains("private bool _favoritesOnly;")).Count(), Is.EqualTo(1),
                "[기능핀] 즐겨찾기 필터 상태 필드 생존.");

            // 세이브 연동 후속(범위 밖) 주석 표기 — 주석 행 한정 스캔
            Assert.That(CommentLines(src, l => l.Contains("게임 세이브 파일 연동은 후속 차수(범위 밖)")), Is.Not.Empty,
                "[주석핀] 즐겨찾기 세이브 연동 후속 표기(범위 밖 선언).");
            Assert.That(CommentLines(src, l => l.Contains("세션 정적 Dictionary 경로 유지")), Is.Not.Empty,
                "[주석핀] 즐겨찾기 상태 저장 = 세션 정적(Dictionary) 경로 유지 표기.");
        }

        // ── ③ 프리셋 저장 — 124×34 r8 #13181F stroke #30363D@0.5 텍스트 #DCE4ED + 안내문 #8B949E + 우측 정렬 ──
        [Test]
        public void T3_PresetSaveButton_SizeAndTruthColors()
        {
            string src = Src();

            Assert.That(CodeLines(src, l => l.Contains("UTKButton.Create(\"💾 프리셋 저장\", OpenNameModal")).Count(), Is.EqualTo(1),
                "[기능핀] 프리셋 저장 버튼 문구·기존 OpenNameModal 경로 생존.");
            Assert.That(CodeLines(src, l => l.Contains("saveBtn.style.width = 124f;")).Count(), Is.EqualTo(1), "[315:236] 저장 버튼 폭 124.");
            Assert.That(CodeLines(src, l => l.Contains("saveBtn.style.height = 34f;")).Count(), Is.EqualTo(1), "[315:236] 저장 버튼 높이 34.");
            Assert.That(CodeLines(src, l => l.Contains("saveBtn.style.backgroundColor = GitHubDark.RowBg;")).Count(), Is.EqualTo(1),
                "[315:236] 저장 버튼 fill #13181F(RowBg).");
            Assert.That(CodeLines(src, l => l.Contains("saveBtn.style.color = GitHubDark.TextBody;")).Count(), Is.EqualTo(1),
                "[315:236] 저장 버튼 텍스트 #DCE4ED.");
            Assert.That(CodeLines(src, l => l.Contains("saveBtn.style.borderTopColor = saveBtn.style.borderBottomColor = saveBtn.style.borderLeftColor = saveBtn.style.borderRightColor = new StyleColor(GlassChrome.Edge);")).Count(), Is.EqualTo(1),
                "[315:236] 저장 버튼 stroke #30363D@0.5.");
            Assert.That(CodeLines(src, l => l.Contains("presetRow.style.justifyContent = Justify.SpaceBetween;")).Count(), Is.EqualTo(1),
                "[315:236] 저장 버튼 우측 정렬(SpaceBetween — 안내문 좌측).");
            Assert.That(CodeLines(src, l => l.Contains("MkLabel(\"선택 레시피를 프리셋으로 저장합니다.\", 13.2f, GitHubDark.TextSub")).Count(), Is.EqualTo(1),
                "[315:236] 안내문 #8B949E 생존.");
        }

        // ── ④ 부족 강조 — 재료 행 587.6×42 r8 #13181F stroke #30363D@0.5 + 부족 #E5AD65 / 충족 #DCE4ED + 헤더 ──
        [Test]
        public void T4_IngredientRow_InsufficientHighlight()
        {
            var rowA = GetPriv<VisualElement>("_ingRowA");
            var rowB = GetPriv<VisualElement>("_ingRowB");
            Assert.That(rowA, Is.Not.Null, "재료 행 A 컨테이너 존재.");
            Assert.That(rowB, Is.Not.Null, "재료 행 B 컨테이너 존재.");

            // 587.6×42 r8 fill #13181F stroke #30363D@0.5 (truth §1 330:71)
            Assert.That(rowA.style.width.value.value, Is.EqualTo(587.6f).Within(0.001f), "[315:236] 재료 행 폭 587.6.");
            Assert.That(rowA.style.height.value.value, Is.EqualTo(42f).Within(0.001f), "[315:236] 재료 행 높이 42.");
            Assert.That(rowB.style.height.value.value, Is.EqualTo(42f).Within(0.001f), "[315:236] 재료 행 높이 42 — B.");
            AssertColor(RowBg, rowA.style.backgroundColor.value, "[315:236] 재료 행 fill #13181F.");
            AssertColor(FluentEdge, rowA.style.borderTopColor.value, "[315:236] 재료 행 stroke #30363D@0.5 — 상면.");
            Assert.That(rowA.style.borderTopLeftRadius.value.value, Is.EqualTo(8f).Within(0.001f), "[315:236] 재료 행 r8 — 좌상.");
            Assert.That(rowA.style.borderBottomRightRadius.value.value, Is.EqualTo(8f).Within(0.001f), "[315:236] 재료 행 r8 — 우하.");

            string src = Src();
            Assert.That(CodeLines(src, l => l.Contains("public static readonly Color WarnOrange  = Hex(0xE5AD65);")), Is.Not.Empty,
                "[소스핀] 부족 강조색 #E5AD65 정의.");
            Assert.That(CodeLines(src, l => l.Contains("ownedA >= 1 ? GitHubDark.TextBody : GitHubDark.WarnOrange")).Count(), Is.EqualTo(1),
                "[315:236] 부족/충족 텍스트 분기 — A.");
            Assert.That(CodeLines(src, l => l.Contains("ownedB >= 1 ? GitHubDark.TextBody : GitHubDark.WarnOrange")).Count(), Is.EqualTo(1),
                "[315:236] 부족/충족 텍스트 분기 — B.");
            Assert.That(CodeLines(src, l => l.Contains("MkLabel(\"재료 요구 / 보유\", 15.6f, GitHubDark.TextBody")).Count(), Is.EqualTo(1),
                "[315:236] \"재료 요구 / 보유\" 헤더 텍스트 #DCE4ED.");
            Assert.That(CodeLines(src, l => l.Contains("row.style.width = 587.6f;")).Count(), Is.EqualTo(1), "[소스핀] 재료 행 폭 587.6f 단일 정의.");
            Assert.That(CodeLines(src, l => l.Contains("row.style.height = 42f;")).Count(), Is.EqualTo(1), "[소스핀] 재료 행 높이 42f 단일 정의.");
        }

        // ── 레이아웃 상수 핀 — 1060×660 본체 · 제작하기 160×40 · (행 42/124×34은 각 T에서 핀) ──
        [Test]
        public void T5_LayoutConstants_WindowAndCraftButton()
        {
            // 본체 1060×660 (truth §1 프레임)
            Assert.That(_win.style.width.value.value, Is.EqualTo(1060f).Within(0.001f), "[315:236] 본체 1060.");
            Assert.That(_win.style.height.value.value, Is.EqualTo(660f).Within(0.001f), "[315:236] 본체 660.");

            // 제작하기 160×40 — 런타임(reflection) + 우측 정렬
            var craftBtn = GetPriv<Button>("_craftBtn");
            Assert.That(craftBtn, Is.Not.Null, "제작 버튼 존재.");
            Assert.That(craftBtn.style.width.value.value, Is.EqualTo(160f).Within(0.001f), "[315:236] 제작하기 폭 160.");
            Assert.That(craftBtn.style.height.value.value, Is.EqualTo(40f).Within(0.001f), "[315:236] 제작하기 높이 40.");
            Assert.That(craftBtn.style.alignSelf.value, Is.EqualTo(Align.FlexEnd), "[315:236] 제작하기 우측 정렬.");
            AssertColor(ChipSelBg, craftBtn.style.backgroundColor.value, "[315:236] 제작하기 fill #254665.");
            AssertColor(ChipSelText, craftBtn.style.color.value, "[315:236] 제작하기 텍스트 #B9DBFF.");

            // 상수 생존 — 소스핀
            string src = Src();
            Assert.That(CodeLines(src, l => l.Contains("private const float WinW = 1060f;")).Count(), Is.EqualTo(1), "[상수핀] WinW 1060f.");
            Assert.That(CodeLines(src, l => l.Contains("private const float WinH = 660f;")).Count(), Is.EqualTo(1), "[상수핀] WinH 660f.");
            Assert.That(CodeLines(src, l => l.Contains("_craftBtn.style.width = 160f;")).Count(), Is.EqualTo(1), "[상수핀] 제작하기 160f.");
            Assert.That(CodeLines(src, l => l.Contains("_craftBtn.style.height = 40f;")).Count(), Is.EqualTo(1), "[상수핀] 제작하기 40f.");

            // 마커 착지 — 주석 행 한정
            Assert.That(CommentLines(src, l => l.Contains(Marker)).Count(), Is.GreaterThanOrEqualTo(5),
                "[마커핀] " + Marker + " 주석 착지(변경 지점마다).");
        }

        // [CraftingFigma315Tests 선례] 코드 라인 스캔 — 주석 행 제외(낱 토큰 어서션의 주석 리터럴 오탐 차단).
        private static System.Collections.Generic.IEnumerable<string> CodeLines(string source, System.Func<string, bool> predicate)
        {
            return source.Split('\n')
                .Select(l => l.TrimStart())
                .Where(l => !l.StartsWith("//", System.StringComparison.Ordinal) && !l.StartsWith("///", System.StringComparison.Ordinal) && predicate(l));
        }

        // 주석 행 한정 스캔 — 마커/범위 선언 주석 착지 확인용.
        private static System.Collections.Generic.IEnumerable<string> CommentLines(string source, System.Func<string, bool> predicate)
        {
            return source.Split('\n')
                .Select(l => l.TrimStart())
                .Where(l => (l.StartsWith("//", System.StringComparison.Ordinal) || l.StartsWith("///", System.StringComparison.Ordinal)) && predicate(l));
        }
    }
}
