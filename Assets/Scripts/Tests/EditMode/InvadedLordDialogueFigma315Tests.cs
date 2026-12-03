using System.Linq;
using System.Reflection;
using NUnit.Framework;
using ProjectName.UI.Toolkit;
using UnityEngine;
using UnityEngine.UIElements;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [251차 C3 Figma 315:123] InvadedLordDialogueUTK 침략 영주 대화 창(520×300) — 크롬색 플루언트 토큰 정합 계약 핀.
    /// 단일 소스: Figma 프레임 315:123 "침략 영주 대화"(520×300) — docs/figma_gap_251/creation-log.md §315:123 진실치.
    ///  ① 본체 크롬 — fill #161B22@0.702 · r14.4(4면) · 보더 1.2 #30363D@0.502 ([R1-글래스] V8 단일값 — 구 #13181F 불투명/r14 폐기)
    ///  ② 타이틀바/닫기 — TitleBar #1C232C@0.702 + 하단 보더 1 #30363D@0.502 + 상단만 r14 · CloseButton #1C232C@0.702 보더 0 r4 유지
    ///  ③ 시맨틱색 유지(무수정) — 영주 라벨 UTKTheme.Gold #E3B341 · 대화 라인 UTKTheme.TextMain #F0F6FC
    ///  ④ 버튼 3종 — 존재/순서/148×42 + variant 클래스(danger/secondary/primary) 공용 UTKButton 경유 핀.
    ///     variant 색은 resolvedStyle 판독이 패널 부착을 요구해 EditMode에서 검증 불가 → Theme.uss 소스핀으로 대체
    ///     (CraftGhostInteraction246Tests 선례 — 명세 허용).
    ///  ⑤ 기능 핀 — 처형=Resolve(true)·풀어주기=Resolve(false)·CanResolve 미제압 게이트 · SetChoicesEnabled(false) 후 비활성.
    ///     라인스캔(CodeLines 패턴: Split('\n')→TrimStart→'//' 시작행 제외 — 주석 리터럴 오탐 방지).
    ///  ⑥ 마커 — [C3-315:123] 주석 착지(주석 행 한정 스캔).
    /// 어서션 단위 규약: StyleLength(.value.value 이중) / StyleFloat(.value 단일) / StyleEnum 비교 금지 /
    /// 색 비교는 4성분 Within(0.002f) / foreach만 / 프라이빗 ctor는 리플렉션 인스턴스화(GuardInfoFigma315Tests 선례).
    /// 실행 판정은 QA 서브에이전트 증거로 확정(구현 서브에이전트는 Unity 배치를 실행하지 않음).
    /// </summary>
    public class InvadedLordDialogueFigma315Tests
    {
        private const string SrcPath = "Assets/Scripts/UI/Toolkit/InvadedLordDialogueUTK.cs";
        private const string UssPath = "Assets/Resources/UI/Theme.uss";
        private const string Marker = "[C3-315:123] 크롬색 플루언트 토큰 통일 (251차 C3) — 시맨틱색·기능 무수정";
        private const string GlassMarker = "[R1-글래스] 본체 크롬 글래스 소급 — V8 단일값 #161B22@0.702 r14.4 (251차)";

        // ── Figma 315:123 진실치 색 상수 ──
        private static readonly Color BodyFill   = new Color(0x16 / 255f, 0x1B / 255f, 0x22 / 255f, 0xB3 / 255f);   // #161B22@0.702 본체 글래스 — [R1-글래스] V8
        private static readonly Color ChromeSub  = new Color(0x1C / 255f, 0x23 / 255f, 0x2C / 255f, 0xB3 / 255f);   // #1C232C@0.702 타이틀바/닫기버튼 — [R1-글래스]
        private static readonly Color FluentEdge = new Color(0x30 / 255f, 0x36 / 255f, 0x3D / 255f, 0x80 / 255f);   // #30363D@0.502
        private static readonly Color GoldLabel  = new Color(0xE3 / 255f, 0xB3 / 255f, 0x41 / 255f, 1f);            // #E3B341 (시맨틱 유지)
        private static readonly Color TextMainC  = new Color(0xF0 / 255f, 0xF6 / 255f, 0xFC / 255f, 1f);            // #F0F6FC (시맨틱 유지)

        private InvadedLordDialogueUTK _win;

        [SetUp]
        public void SetUp()
        {
            // 프라이빗 매개변수 없는 생성자 — GuardInfoFigma315Tests 선례(싱글턴 정적 상태 오염 없이 순수 트리 구성).
            _win = (InvadedLordDialogueUTK)typeof(InvadedLordDialogueUTK)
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
            var f = typeof(InvadedLordDialogueUTK).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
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

        // ── ① 본체 크롬 — 520×300 · #13181F · r14(4면) · 보더 1.2 #30363D@0.502 [315:123] ──
        [Test]
        public void T1_Body_Chrome_FluentTokens()
        {
            Assert.That(_win.style.width.value.value, Is.EqualTo(520f).Within(0.001f), "[315:123] 본체 520.");
            Assert.That(_win.style.height.value.value, Is.EqualTo(300f).Within(0.001f), "[315:123] 본체 300.");
            AssertColor(BodyFill, _win.style.backgroundColor.value, "[315:123] 본체 fill #161B22@0.702 — [R1-글래스] V8 단일값(구 #13181F 불투명 폐기).");

            Assert.That(_win.style.borderTopLeftRadius.value.value, Is.EqualTo(14.4f).Within(0.001f), "[315:123] 본체 r14.4 — 좌상([R1-글래스], 구 r14 폐기).");
            Assert.That(_win.style.borderTopRightRadius.value.value, Is.EqualTo(14.4f).Within(0.001f), "[315:123] 본체 r14.4 — 우상.");
            Assert.That(_win.style.borderBottomLeftRadius.value.value, Is.EqualTo(14.4f).Within(0.001f), "[315:123] 본체 r14.4 — 좌하.");
            Assert.That(_win.style.borderBottomRightRadius.value.value, Is.EqualTo(14.4f).Within(0.001f), "[315:123] 본체 r14.4 — 우하.");

            Assert.That(_win.style.borderTopWidth.value, Is.EqualTo(1.2f).Within(0.001f), "[315:123] 본체 보더 두께 1.2.");
            Assert.That(_win.style.borderBottomWidth.value, Is.EqualTo(1.2f).Within(0.001f), "[315:123] 본체 보더 두께 하면.");
            Assert.That(_win.style.borderLeftWidth.value, Is.EqualTo(1.2f).Within(0.001f), "[315:123] 본체 보더 두께 좌면.");
            Assert.That(_win.style.borderRightWidth.value, Is.EqualTo(1.2f).Within(0.001f), "[315:123] 본체 보더 두께 우면.");
            AssertColor(FluentEdge, _win.style.borderTopColor.value, "[315:123] 본체 보더 #30363D@0.502 — 상면.");
            AssertColor(FluentEdge, _win.style.borderBottomColor.value, "[315:123] 본체 보더 — 하면.");
            AssertColor(FluentEdge, _win.style.borderLeftColor.value, "[315:123] 본체 보더 — 좌면.");
            AssertColor(FluentEdge, _win.style.borderRightColor.value, "[315:123] 본체 보더 — 우면.");
        }

        // ── ② 타이틀바 #1C232C + 하단 보더 #30363D@0.502 + 상단 r14 · CloseButton r4 [315:124~126] ──
        [Test]
        public void T2_TitleBar_And_CloseButton()
        {
            var titleBar = _win.Q("TitleBar");
            Assert.That(titleBar, Is.Not.Null, "표준 크롬 타이틀바 존재.");
            AssertColor(ChromeSub, titleBar.style.backgroundColor.value, "[315:124] TitleBar fill #1C232C@0.702 — [R1-글래스].");
            Assert.That(titleBar.style.borderBottomWidth.value, Is.EqualTo(1f).Within(0.001f), "[315:125] TitleDivider 경계선 1px — borderBottomWidth 경유.");
            AssertColor(FluentEdge, titleBar.style.borderBottomColor.value, "[315:125] TitleDivider #30363D@0.502 — borderBottomColor 경유.");
            Assert.That(titleBar.style.borderTopLeftRadius.value.value, Is.EqualTo(14f).Within(0.001f), "[315:123] TitleBar 상단 r14 — 좌상.");
            Assert.That(titleBar.style.borderTopRightRadius.value.value, Is.EqualTo(14f).Within(0.001f), "[315:123] TitleBar 상단 r14 — 우상.");

            var closeBtn = _win.Q<Button>("CloseButton");
            Assert.That(closeBtn, Is.Not.Null, "CloseButton 존재.");
            AssertColor(ChromeSub, closeBtn.style.backgroundColor.value, "[315:126] CloseButton fill #1C232C@0.702 — [R1-글래스].");
            Assert.That(closeBtn.style.borderTopWidth.value, Is.EqualTo(0f).Within(0.001f), "[315:126] CloseButton 보더 0 — 상면.");
            Assert.That(closeBtn.style.borderLeftWidth.value, Is.EqualTo(0f).Within(0.001f), "[315:126] CloseButton 보더 0 — 좌면.");
            Assert.That(closeBtn.style.borderTopLeftRadius.value.value, Is.EqualTo(4f).Within(0.001f), "[315:126] CloseButton r4 — 좌상.");
            Assert.That(closeBtn.style.borderBottomRightRadius.value.value, Is.EqualTo(4f).Within(0.001f), "[315:126] CloseButton r4 — 우하 유지.");
        }

        // ── ③ 시맨틱색 유지 — 영주 라벨 UTKTheme.Gold · 대화 라인 UTKTheme.TextMain (무수정 계약) [315:132/133] ──
        [Test]
        public void T3_SemanticColors_Preserved()
        {
            var lordLabel = PrivateField<Label>("_lordLabel");
            Assert.That(lordLabel, Is.Not.Null, "영주 라벨 존재.");
            AssertColor(GoldLabel, lordLabel.style.color.value, "[315:132] 영주 라벨 #E3B341 — UTKTheme.Gold 유지(시맨틱색 무수정).");

            var line = PrivateField<Label>("_line");
            Assert.That(line, Is.Not.Null, "대화 라인 라벨 존재.");
            AssertColor(TextMainC, line.style.color.value, "[315:133] 대화 라인 #F0F6FC — UTKTheme.TextMain 유지(시맨틱색 무수정).");

            // 정적 팔레트 핀 — 소스가 UTKTheme 시맨틱색을 계속 참조(텍스트색 무수정 계약).
            Assert.That(Src(), Does.Contain("UTKTheme.Gold"), "영주 라벨 UTKTheme.Gold 참조 유지.");
            Assert.That(Src(), Does.Contain("UTKTheme.TextMain"), "대화 라인 UTKTheme.TextMain 참조 유지.");
        }

        // ── ④ 버튼 3종 — 존재/순서/148×42 + 공용 UTKButton variant 클래스 핀 [315:127~129] ──
        [Test]
        public void T4_ChoiceButtons_Order_Size_And_Variants()
        {
            var choices = PrivateField<VisualElement>("_choices");
            Assert.That(choices, Is.Not.Null, "선택지 컨테이너 존재.");

            // 런타임 계약 재현 — 버튼 구성은 Open(encounter) 경유 BuildChoices()에서 수행(ctor 미구성 → 신규 인스턴스는 0개가 정상).
            // BuildChoices는 콜백 람다만 등록하고 _encounter를 읽지 않아 encounter 없이 호출 안전.
            typeof(InvadedLordDialogueUTK)
                .GetMethod("BuildChoices", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(_win, null);

            var buttons = new System.Collections.Generic.List<Button>();
            foreach (var child in choices.Children())
                if (child is Button b) buttons.Add(b);

            Assert.That(buttons.Count, Is.EqualTo(3), "[315:127~129] 선택지 버튼 3종.");
            Assert.That(buttons[0].name, Is.EqualTo("InvadedLordChoice_처형하기"), "[315:127] 1번 = 처형하기(Danger).");
            Assert.That(buttons[1].name, Is.EqualTo("InvadedLordChoice_추궁하기"), "[315:128] 2번 = 추궁하기(Secondary).");
            Assert.That(buttons[2].name, Is.EqualTo("InvadedLordChoice_풀어주기"), "[315:129] 3번 = 풀어주기(Primary).");

            Assert.That(buttons[0].style.width.value.value, Is.EqualTo(148f).Within(0.001f), "[315:127] 버튼 폭 148.");
            Assert.That(buttons[0].style.height.value.value, Is.EqualTo(42f).Within(0.001f), "[315:127] 버튼 높이 42.");
            Assert.That(buttons[1].style.width.value.value, Is.EqualTo(148f).Within(0.001f), "[315:128] 버튼 폭 148.");
            Assert.That(buttons[2].style.width.value.value, Is.EqualTo(148f).Within(0.001f), "[315:129] 버튼 폭 148.");
            Assert.That(buttons[2].style.height.value.value, Is.EqualTo(42f).Within(0.001f), "[315:129] 버튼 높이 42.");

            // variant 이름 어서션(우선) — 공용 UTKButton.Create가 부여하는 클래스 핀.
            Assert.That(buttons[0].ClassListContains("utk-btn--danger"), Is.True, "[315:127] Danger variant 클래스.");
            Assert.That(buttons[1].ClassListContains("utk-btn--secondary"), Is.True, "[315:128] Secondary variant 클래스.");
            Assert.That(buttons[2].ClassListContains("utk-btn--primary"), Is.True, "[315:129] Primary variant 클래스.");

            // variant 색(resolvedStyle 보조) — resolvedStyle은 패널 부착을 요구해 EditMode 판정 불가 →
            // 공용 Theme.uss 소스핀으로 대체(CraftGhostInteraction246Tests 선례 — 명세 허용).
            string uss = System.IO.File.ReadAllText(UssPath);
            Assert.That(uss, Does.Contain(".utk-btn--danger"), "공용 Danger variant 정의 존재.");
            Assert.That(uss, Does.Contain("--c-health-red"), "Danger 배경 변수 정의 존재.");
            Assert.That(uss, Does.Contain("#F85149"), "[315:127] Danger #F85149 — 공용 variant 경유.");
            Assert.That(uss, Does.Contain(".utk-btn--primary"), "공용 Primary variant 정의 존재.");
            Assert.That(uss, Does.Contain("--c-accent-magic"), "Primary 배경 변수 정의 존재.");
            Assert.That(uss, Does.Contain("#58A6FF"), "[315:129] Primary #58A6FF — 공용 variant 경유.");
            Assert.That(uss, Does.Contain(".utk-btn--secondary"), "공용 Secondary variant 정의 존재.");
            // Δ 기록: Secondary 공용값 #21262D@0.6 — Figma 315:128 #1C232C와 근사(공용 UTKButton 무수정 원칙).
            Assert.That(uss, Does.Contain("rgba(33, 38, 45, 0.6)"), "[315:128] Secondary 공용 배경 유지 — 근사 기록.");
        }

        // ── ⑤ 기능 핀 — 처형=Resolve(true)·풀어주기=Resolve(false)·CanResolve 미제압 게이트 ──
        [Test]
        public void T5_FunctionPins_SourceLineScan()
        {
            string src = Src();

            // 선택지 → 콜백 → variant 바인딩
            Assert.That(CodeLines(src, l => l.Contains("AddChoice(\"처형하기\", OnExecute") && l.Contains("Danger")), Is.Not.Empty,
                "[315:127] 처형하기 → OnExecute(Danger) 바인딩.");
            Assert.That(CodeLines(src, l => l.Contains("AddChoice(\"추궁하기\", OnInterrogate") && l.Contains("Secondary")), Is.Not.Empty,
                "[315:128] 추궁하기 → OnInterrogate(Secondary) 바인딩.");
            Assert.That(CodeLines(src, l => l.Contains("AddChoice(\"풀어주기\", OnRelease") && l.Contains("Primary")), Is.Not.Empty,
                "[315:129] 풀어주기 → OnRelease(Primary) 바인딩.");

            // Resolve 방향 — 처형=true · 풀어주기=false
            Assert.That(CodeLines(src, l => l.Contains("_encounter.Resolve(true)")), Is.Not.Empty,
                "[기능핀] 처형 = Resolve(true).");
            Assert.That(CodeLines(src, l => l.Contains("_encounter.Resolve(false)")), Is.Not.Empty,
                "[기능핀] 풀어주기 = Resolve(false).");

            // CanResolve 게이트 — 처분 실행 경로(OnExecute/OnRelease) 2곳에서 선두 가드
            Assert.That(CodeLines(src, l => l.Contains("if (!CanResolve()) return;")).Count(), Is.EqualTo(2),
                "[기능핀] CanResolve 게이트 — OnExecute/OnRelease 선두 가드 2곳.");

            // 미제압 게이트 — Defeated 상태에서만 처분 허용
            Assert.That(CodeLines(src, l => l.Contains("EncounterState.Defeated) return true;")), Is.Not.Empty,
                "[기능핀] CanResolve — Defeated 상태 통과(return true).");
            Assert.That(CodeLines(src, l => l.Contains("먼저 공격해 굴복시켜야 한다")), Is.Not.Empty,
                "[기능핀] CanResolve — 미제압 시 진입 거부 메시지.");

            // 처분 후 선택지 비활성
            Assert.That(CodeLines(src, l => l.Contains("SetChoicesEnabled(false);")).Count(), Is.EqualTo(2),
                "[기능핀] 처형/풀어주기 성공 후 선택지 비활성 2곳.");
        }

        // ── ⑥ 마커 주석 착지 라인스캔 + 플루언트 토큰 코드 착지 ──
        [Test]
        public void T6_Marker_And_CodeLine_Scan()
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
                "[C3-315:123] 마커 주석 착지(파일 헤더 + ApplyFluentChrome) — 주석 행 한정 스캔.");

            // [R1-글래스] 글래스 소급 마커 — 주석 행 한정 스캔.
            int glassHits = 0;
            foreach (var line in src.Split('\n'))
            {
                var t = line.TrimStart();
                if (t.StartsWith("//", System.StringComparison.Ordinal) && t.Contains(GlassMarker))
                    glassHits++;
            }
            Assert.That(glassHits, Is.GreaterThanOrEqualTo(2),
                "[R1-글래스] 글래스 소급 마커 주석 2곳 착지 — 주석 행 한정 스캔.");

            // 신값 코드 착지 — 주석 행 제외 후 실제 코드 라인에서 확인.
            Assert.That(CodeLines(src, l => l.Contains("UTKTheme.GlassPanelFill")), Is.Not.Empty,
                "[R1-글래스] Body → UTKTheme.GlassPanelFill 경유 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("new Color32(0x1C, 0x23, 0x2C, 0xB3)")), Is.Not.Empty,
                "[R1-글래스] ChromeSub 알파 0.702 칩 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("new Color32(0x30, 0x36, 0x3D, 0x80)")), Is.Not.Empty,
                "[C3-315:123] Edge #30363D@0.502 플루언트 토큰 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("borderTopLeftRadius = UTKTheme.GlassRadius")), Is.Not.Empty,
                "[R1-글래스] 본체 r14.4 코드 착지.");
            Assert.That(CodeLines(src, l => l.Contains("ApplyFluentChrome()")), Is.Not.Empty,
                "[C3-315:123] ApplyFluentChrome 호출/정의 코드 착지.");

            // 구값 코드 부재 — InvadedLord는 원래 공용 크롬(UTKTheme)을 썼으므로 구 팔레트 리터럴이 소스에 잔존하면 안 된다.
            Assert.That(CodeLines(src, l => l.Contains("0x161B22")), Is.Empty,
                "[315:123] 구 팔레트(Panel 구값) 코드 잔존 금지.");
            Assert.That(CodeLines(src, l => l.Contains("Hex(0x13181F)")), Is.Empty,
                "[R1-글래스] 구 본체 #13181F 코드 잔존 금지.");
            Assert.That(CodeLines(src, l => l.Contains("0x2E343D")), Is.Empty,
                "[315:123] 구 Stroke 코드 잔존 금지.");
            Assert.That(CodeLines(src, l => l.Contains("0x21262D")), Is.Empty,
                "[315:123] 구 보조패널 코드 잔존 금지.");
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
