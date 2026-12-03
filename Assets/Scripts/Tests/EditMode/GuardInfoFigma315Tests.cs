using System.Reflection;
using System.Linq;
using NUnit.Framework;
using ProjectName.UI.Toolkit;
using UnityEngine;
using UnityEngine.UIElements;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [251차 C2 Figma 315:73] GuardInfoUTK 병사 정보 창(780×560) — 크롬색 플루언트 토큰 정합 계약 핀.
    /// 단일 소스: Figma 프레임 315:73 "병사 정보"(780×560) — docs/figma_gap_251/creation-log.md §315:73 진실치.
    ///  ① 본체 크롬 — fill #161B22@0.702 · r14.4(4면) · 스트로크 #30363D@0.502 1px ([R1-글래스] V8 단일값 — 구 #13181F 불투명/r14 폐기)
    ///  ② 타이틀바/닫기 — TitleBar #1C232C@0.702(글래스 칩) · TitleDivider #30363D@0.502 · CloseButton #1C232C 불투명 r4 유지
    ///  ③ 슬롯 인셋/장비등록 — 인셋 #0B0E14 + 스트로크 #30363D@0.502 · 장비등록 버튼 배경 #1C232C(Secondary 경유)
    ///  ④ 시맨틱색 유지(무수정) — HP fill #3FB950 · 중독 라벨 #A371F7 · 섹션헤더 Gold #E3B341 · 이름 Accent #58A6FF
    ///     + GitHubDark 정적 팔레트 선언 핀(BgBase/TextMain/TextSub/Danger 포함 — 크롬색만 진화)
    ///  ⑤ 마커/구값 라인스캔 — [C2-315:73] 마커 주석 2곳 착지(주석 행 한정 스캔) + CodeLines 패턴
    ///     (Split('\n')→TrimStart→'//' 시작행 제외 필터 후 검사; 주석 리터럴 오탐 방지)으로 신값 코드 착지/구값 코드 부재 판정.
    /// Δ: Stroke가 hover 배경 겸용 → 반투명 hover는 근사(소스 주석 기록). 실행 판정은 QA 서브에이전트 증거로 확정
    ///    (구현 서브에이전트는 Unity 배치를 실행하지 않음).
    /// </summary>
    public class GuardInfoFigma315Tests
    {
        private const string SrcPath = "Assets/Scripts/UI/Toolkit/GuardInfoUTK.cs";
        private const string Marker = "[C2-315:73] 크롬색 플루언트 토큰 통일 (251차 C2) — 시맨틱색 유지, 기능 무수정";
        private const string GlassMarker = "[R1-글래스] 본체 크롬 글래스 소급 — V8 단일값 #161B22@0.702 r14.4 (251차)";

        // ── Figma 315:73 진실치 색 상수 ──
        private static readonly Color BodyFill   = new Color(0x16 / 255f, 0x1B / 255f, 0x22 / 255f, 0xB3 / 255f);   // #161B22@0.702 본체 글래스 — [R1-글래스] V8
        private static readonly Color ChromeSub  = new Color(0x1C / 255f, 0x23 / 255f, 0x2C / 255f, 1f);            // #1C232C 타이틀바/버튼/행
        private static readonly Color TitleGlass  = new Color(0x1C / 255f, 0x23 / 255f, 0x2C / 255f, 0xB3 / 255f);  // #1C232C@0.702 타이틀바 글래스 칩 — [R1-글래스]
        private static readonly Color InsetFill  = new Color(0x0B / 255f, 0x0E / 255f, 0x14 / 255f, 1f);            // #0B0E14 슬롯/게이지 인셋
        private static readonly Color FluentEdge = new Color(0x30 / 255f, 0x36 / 255f, 0x3D / 255f, 0x80 / 255f);   // #30363D@0.502
        private static readonly Color HealthGrn  = new Color(0x3F / 255f, 0xB9 / 255f, 0x50 / 255f, 1f);            // #3FB950 (시맨틱 유지)
        private static readonly Color EpicPurple = new Color(0xA3 / 255f, 0x71 / 255f, 0xF7 / 255f, 1f);            // #A371F7 (시맨틱 유지)
        private static readonly Color GoldHeader = new Color(0xE3 / 255f, 0xB3 / 255f, 0x41 / 255f, 1f);            // #E3B341 (시맨틱 유지)
        private static readonly Color AccentBlue = new Color(0x58 / 255f, 0xA6 / 255f, 0xFF / 255f, 1f);            // #58A6FF (시맨틱 유지)

        private GuardInfoUTK _win;

        [SetUp]
        public void SetUp()
        {
            // 프라이빗 매개변수 없는 생성자 — WarehouseStorageFigmaParityTests 선례(싱글턴 정적 상태 오염 없이 순수 트리 구성).
            _win = (GuardInfoUTK)typeof(GuardInfoUTK)
                .GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null, System.Type.EmptyTypes, null)
                .Invoke(null);
        }

        [TearDown]
        public void TearDown()
        {
            if (_win != null) _win.Hide();   // 미표시 인스턴스 — Hide는 !_isOpen no-op 가드
        }

        private static string Src() => System.IO.File.ReadAllText(SrcPath);

        private T PrivateField<T>(string name) where T : class
        {
            var f = typeof(GuardInfoUTK).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(f, Is.Not.Null, $"private 필드 {name} 존재 — 리플렉션 경로 유지.");
            return f.GetValue(_win) as T;
        }

        private static void AssertColor(Color expected, Color actual, string message)
        {
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(0.002f), message + " (r)");
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(0.002f), message + " (g)");
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(0.002f), message + " (b)");
            Assert.That(actual.a, Is.EqualTo(expected.a).Within(0.002f), message + " (a)");
        }

        // ── ① 본체 크롬 — 780×560 · #13181F · r14(4면) · 스트로크 #30363D@0.502 1px [315:73] ──
        [Test]
        public void T1_Body_Chrome_FluentTokens()
        {
            Assert.That(_win.style.width.value.value, Is.EqualTo(780f).Within(0.001f), "[315:73] 본체 780.");
            Assert.That(_win.style.height.value.value, Is.EqualTo(560f).Within(0.001f), "[315:73] 본체 560.");
            AssertColor(BodyFill, _win.style.backgroundColor.value, "[315:73] 본체 fill #161B22@0.702 — [R1-글래스] V8 단일값(구 #13181F 불투명 폐기).");

            Assert.That(_win.style.borderTopLeftRadius.value.value, Is.EqualTo(14.4f).Within(0.001f), "[315:73] 본체 r14.4 — 좌상([R1-글래스], 구 r14 폐기).");
            Assert.That(_win.style.borderTopRightRadius.value.value, Is.EqualTo(14.4f).Within(0.001f), "[315:73] 본체 r14.4 — 우상.");
            Assert.That(_win.style.borderBottomLeftRadius.value.value, Is.EqualTo(14.4f).Within(0.001f), "[315:73] 본체 r14.4 — 좌하.");
            Assert.That(_win.style.borderBottomRightRadius.value.value, Is.EqualTo(14.4f).Within(0.001f), "[315:73] 본체 r14.4 — 우하.");

            Assert.That(_win.style.borderTopWidth.value, Is.EqualTo(1f).Within(0.001f), "[315:73] 본체 스트로크 두께 1px.");
            AssertColor(FluentEdge, _win.style.borderTopColor.value, "[315:73] 본체 스트로크 #30363D@0.502 (구 #2E343D 불투명 폐기).");
            AssertColor(FluentEdge, _win.style.borderBottomColor.value, "[315:73] 본체 스트로크 하면.");
        }

        // ── ② 타이틀바 #1C232C + 디바이더 스트로크 · CloseButton r4 유지 [315:74/75/76] ──
        [Test]
        public void T2_TitleBar_And_CloseButton()
        {
            var titleBar = _win.Q("TitleBar");
            Assert.That(titleBar, Is.Not.Null, "표준 크롬 타이틀바 존재.");
            AssertColor(TitleGlass, titleBar.style.backgroundColor.value, "[315:74] TitleBar fill #1C232C@0.702 — [R1-글래스] 글래스 칩(구 불투명 PanelSub 폐기).");
            AssertColor(FluentEdge, titleBar.style.borderBottomColor.value, "[315:75] TitleDivider #30363D@0.502 — borderBottomColor 경유.");

            var closeBtn = _win.Q<Button>("CloseButton");
            Assert.That(closeBtn, Is.Not.Null, "CloseButton 존재.");
            Assert.That(closeBtn.style.borderTopLeftRadius.value.value, Is.EqualTo(4f).Within(0.001f), "[315:76] CloseButton r4 — 좌상 유지.");
            Assert.That(closeBtn.style.borderBottomRightRadius.value.value, Is.EqualTo(4f).Within(0.001f), "[315:76] CloseButton r4 — 우하 유지.");
            AssertColor(ChromeSub, closeBtn.style.backgroundColor.value, "[315:76] CloseButton fill #1C232C — PanelSub 경유.");
        }

        // ── ③ 슬롯 인셋 #0B0E14 + 스트로크 #30363D@0.502 · 장비등록 버튼 배경 #1C232C [315:77~84] ──
        [Test]
        public void T3_SlotInset_And_GearRegisterButton()
        {
            var face = _win.Q("Face");
            Assert.That(face, Is.Not.Null, "좌측 외형 인셋 Face 존재.");
            AssertColor(InsetFill, face.style.backgroundColor.value, "[315:77] 인셋 fill #0B0E14 (BgBase 유지).");
            AssertColor(FluentEdge, face.style.borderTopColor.value, "[315:77] 인셋 스트로크 상면 #30363D@0.502.");
            AssertColor(FluentEdge, face.style.borderBottomColor.value, "[315:77] 인셋 스트로크 하면.");
            AssertColor(FluentEdge, face.style.borderLeftColor.value, "[315:77] 인셋 스트로크 좌면.");
            AssertColor(FluentEdge, face.style.borderRightColor.value, "[315:77] 인셋 스트로크 우면.");

            var gearSlot = _win.Q("GearSlot_무기");
            Assert.That(gearSlot, Is.Not.Null, "장비 슬롯 1번(무기) 존재 — 6슬롯 [315:78~83].");
            AssertColor(InsetFill, gearSlot.style.backgroundColor.value, "[315:78] 슬롯 인셋 fill #0B0E14.");
            AssertColor(FluentEdge, gearSlot.style.borderTopColor.value, "[315:78] 슬롯 스트로크 #30363D@0.502.");

            var equipBtn = PrivateField<Button>("_equipBtn");
            Assert.That(equipBtn, Is.Not.Null, "🛠️ 장비 등록 버튼 존재 [315:84].");
            AssertColor(ChromeSub, equipBtn.style.backgroundColor.value, "[315:84] 장비등록 버튼 fill #1C232C — Secondary variant 경유(구 #21262D 폐기).");
        }

        // ── ④ 시맨틱색 유지 — HP #3FB950 · 중독 #A371F7 · 섹션헤더 골드 #E3B341 · 이름 #58A6FF ──
        [Test]
        public void T4_SemanticColors_Preserved()
        {
            var hpFill = PrivateField<VisualElement>("_hpFill");
            Assert.That(hpFill, Is.Not.Null, "HP 게이지 fill 존재.");
            AssertColor(HealthGrn, hpFill.style.backgroundColor.value, "[315:86] HP fill #3FB950 — 시맨틱(건강색) 유지.");

            var addiction = PrivateField<Label>("_addictionLabel");
            Assert.That(addiction, Is.Not.Null, "중독 라벨 존재.");
            AssertColor(EpicPurple, addiction.style.color.value, "[315:92] 중독 라벨 #A371F7 — 시맨틱(epic) 유지.");

            var gearHeader = _win.Query<Label>().Where(l => l.text == "📦 장착 장비").ToList().FirstOrDefault();   // UQueryBuilder는 First/ToList 내장 — FirstOrDefault 확장 미적용(CS1061) → ToList 경유
            Assert.That(gearHeader, Is.Not.Null, "장착 장비 섹션헤더 존재.");
            AssertColor(GoldHeader, gearHeader.style.color.value, "[315:93] 섹션헤더 Gold #E3B341 — 시맨틱 유지.");

            var nameLabel = PrivateField<Label>("_nameLabel");
            Assert.That(nameLabel, Is.Not.Null, "이름 라벨 존재.");
            AssertColor(AccentBlue, nameLabel.style.color.value, "[315:90] 이름 Accent #58A6FF — 시맨틱 유지.");
        }

        // ── ⑤-a GitHubDark 팔레트 선언 핀 — 크롬색만 진화, 시맨틱색 선언 무수정 ──
        [Test]
        public void T5_Palette_Declaration_Pins()
        {
            string src = Src();
            // 신값(크롬) — Figma 진실치 선언
            Assert.That(src, Does.Contain("UTKTheme.GlassPanelFill"), "[315:73] Panel → UTKTheme.GlassPanelFill 경유 선언 — [R1-글래스].");
            Assert.That(src, Does.Contain("Hex(0x1C232C)"), "[315:74] PanelSub #1C232C 선언.");
            Assert.That(src, Does.Contain("new Color32(0x1C, 0x23, 0x2C, 0xB3)"), "[R1-글래스] TitleGlass #1C232C@0.702 선언.");
            Assert.That(src, Does.Contain("new Color32(0x30, 0x36, 0x3D, 0x80)"), "[315:73] Stroke #30363D@0.502 선언.");
            // 시맨틱색 — 선언 무수정(유지 계약)
            Assert.That(src, Does.Contain("Hex(0x0B0E14)"), "BgBase #0B0E14 유지.");
            Assert.That(src, Does.Contain("Hex(0x58A6FF)"), "Accent #58A6FF 유지.");
            Assert.That(src, Does.Contain("Hex(0xE3B341)"), "Gold #E3B341 유지.");
            Assert.That(src, Does.Contain("Hex(0xF0F6FC)"), "TextMain #F0F6FC 유지.");
            Assert.That(src, Does.Contain("Hex(0x8B949E)"), "TextSub #8B949E 유지.");
            Assert.That(src, Does.Contain("Hex(0xF85149)"), "Danger #F85149 유지.");
            Assert.That(src, Does.Contain("Hex(0xA371F7)"), "RankEpic #A371F7 유지.");
            Assert.That(src, Does.Contain("Hex(0x3FB950)"), "Health #3FB950 유지.");
        }

        // ── ⑤-b 마커 주석 착지 라인스캔 + 코드 라인 한정 신값/구값 스캔(CodeLines 패턴) ──
        [Test]
        public void T6_Marker_And_CodeLine_Scan()
        {
            string src = Src();

            // 마커 주석 존재 — 주석 행 한정 스캔(코드 문자열 리터럴 오탐 방지): 파일 헤더 + ApplyGitHubDarkStyle 2곳.
            int markerHits = 0;
            foreach (var line in src.Split('\n'))
            {
                var t = line.TrimStart();
                if (t.StartsWith("//", System.StringComparison.Ordinal) && t.Contains(Marker))
                    markerHits++;
            }
            Assert.That(markerHits, Is.GreaterThanOrEqualTo(2),
                "[C2-315:73] 마커 주석 2곳 착지(파일 헤더 + ApplyGitHubDarkStyle) — 주석 행 한정 스캔.");

            // [R1-글래스] 글래스 소급 마커 — 주석 행 한정 스캔(헤더 + ApplyGitHubDarkStyle).
            int glassHits = 0;
            foreach (var line in src.Split('\n'))
            {
                var t = line.TrimStart();
                if (t.StartsWith("//", System.StringComparison.Ordinal) && t.Contains(GlassMarker))
                    glassHits++;
            }
            Assert.That(glassHits, Is.GreaterThanOrEqualTo(2),
                "[R1-글래스] 글래스 소급 마커 주석 2곳 착지 — 주석 행 한정 스캔.");

            // 신값 코드 착지 — 주석 행 제외 후 실제 코드 라인에서 확인(주석 리터럴 오탐 차단).
            Assert.That(CodeLines(src, l => l.Contains("new Color32(0x30, 0x36, 0x3D, 0x80)")), Is.Not.Empty,
                "[C2-315:73] Stroke 플루언트 토큰 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("UTKTheme.GlassPanelFill") || l.Contains("Hex(0x1C232C)")), Is.Not.Empty,
                "[R1-글래스] Panel 글래스 경유/PanelSub 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("borderTopLeftRadius = UTKTheme.GlassRadius")), Is.Not.Empty,
                "[R1-글래스] 본체 r14.4 코드 착지.");

            // 구값 코드 부재 — 구값 기록 주석은 허용('//' 시작행 제외 필터가 오탐 차단), 코드 라인 잔존 금지.
            Assert.That(CodeLines(src, l => l.Contains("0x161B22")), Is.Empty,
                "[315:73] 구 Panel #161B22 코드 잔존 금지(주석 구값 기록만 허용).");
            Assert.That(CodeLines(src, l => l.Contains("Hex(0x13181F)")), Is.Empty,
                "[R1-글래스] 구 본체 #13181F 코드 잔존 금지(주석 구값 기록만 허용).");
            Assert.That(CodeLines(src, l => l.Contains("0x21262D")), Is.Empty,
                "[315:74] 구 PanelSub #21262D 코드 잔존 금지.");
            Assert.That(CodeLines(src, l => l.Contains("0x2E343D")), Is.Empty,
                "[315:73] 구 Stroke #2E343D 코드 잔존 금지.");
            Assert.That(CodeLines(src, l => l.Contains("borderBottomLeftRadius = 8f") || l.Contains("borderBottomRightRadius = 8f")), Is.Empty,
                "[315:73] 본체 r8 코드 잔존 금지(타이틀바 상면 r8은 구조 유지 허용).");

            // Δ 기록 — Stroke hover 겸용 반투명 근사 주석 유지
            Assert.That(src, Does.Contain("반투명 hover는 근사"),
                "[315:73 Δ] Stroke hover 겸용 근사 기록 유지.");
        }

        // [Figma124/SoldierInteract314 선례] 라인 스캔 — 주석 행 제거 후 실제 코드 라인만 필터(낱 토큰 금지 어서션의 주석 리터럴 오탐 차단).
        private static System.Collections.Generic.IEnumerable<string> CodeLines(string source, System.Func<string, bool> predicate)
        {
            return source.Split('\n')
                .Select(l => l.TrimStart())
                .Where(l => !l.StartsWith("//", System.StringComparison.Ordinal) && predicate(l));
        }
    }
}
