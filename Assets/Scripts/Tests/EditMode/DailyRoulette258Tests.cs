// ============================================================================
// [258차 v2] 데일리 룰렛(슬롯머신형 단일 세로 릴 상태이상 추첨) EditMode 계약테스트
//  · 대상: Assets/Scripts/UI/Toolkit/DailyRouletteUTK.cs(Phase B v2 슬롯 위젯)
//          Assets/Scripts/Systems/DailyRouletteSystem.cs(Phase C 9시 스케줄러 — 무변경)
//          Assets/Scripts/UI/Toolkit/StatusEffectBarUTK.cs([258차] 글리프 위임 2점)
//  · 스펙: docs/258_ROUND_SPEC.md 5차 확정(슬롯머신형) + 슬롯 v2 진실원장(349:99) Phase B/C 계약테스트 항목.
//    구 빠칭코 회전판 핀(랩 각도/배지 원주 기하/손잡이)은 v2 슬롯 핀(밴드 top 수렴/커버리지/팝아웃 기하)으로 교체.
//  · 관식: CombatantStatusEffect257Tests(소스핀/Read 헬퍼/정적 격리) + UTKWindowExclusivity254Tests
//    (실창 EditMode 구성 — LogAssert.ignoreFailingMessages + UTKWindowManager Ensure 잔재 정리) 선례.
//  · EditMode 제약: AddComponent-Awake 미호출 → 시스템 행위는 HandleTimeChanged/StartRoulette internal
//    직접 주입(63-B TickCore 선례), 위젯 연출은 StartSpinForTest/AdvanceSpinForTest 주입 경유.
//  · 런타임 시각 연출(스케줄러 틱/실시간 감속)은 Play 게이트 별도 — 본 파일은 순수 수학+배선+격리 행위만.
// ============================================================================

using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using ProjectName.Systems;
using ProjectName.UI.Toolkit;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [258차 v2] DailyRoulette258Tests —
    /// ①로스터 칩 14종 색 원장 핀(α0.80 + 라벨 위임) ②심볼 도형 동일성 핀(BuildGlyphWithColor 위임·복제 없음)
    /// ③스크롤 감속 상수/곡선 핀 ④릴 밴드 수렴(윈바 정렬)·커버리지·팝아웃 기하 핀
    /// ⑤배선 핀(구독·통보·폴백·자동 개시·잔상·당첨 칩 하이라이트)
    /// ⑥시스템 동작(발동 시각·1일 1회 가드·스킵 무발동·균등 풀·AddEffect 연결).
    /// </summary>
    public class DailyRoulette258Tests
    {
        private static string Read(string path)
        {
            var full = Path.Combine(Application.dataPath, path.Replace("Assets/", ""));
            return File.Exists(full) ? File.ReadAllText(full) : "";
        }

        private static int CountOf(string src, string token)
        {
            int count = 0, idx = 0;
            while ((idx = src.IndexOf(token, idx, System.StringComparison.Ordinal)) >= 0)
            {
                count++;
                idx += token.Length;
            }
            return count;
        }

        private bool _prevIgnoreFailingMessages;
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            _prevIgnoreFailingMessages = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true;   // 254 선례 — EditMode 무해 경고 오판 차단
            DailyRouletteSystem.ResetForTest();
            PlayerStatusEffectSystem.ResetForTest();
            DailyRouletteUTK.ResetForTest();
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                // 위젯 격리 — 구독 해지 + 창 닫기(스택 잔존 방지). 정리 순서: 위젯 → 시스템 → PSE.
                DailyRouletteUTK.ResetForTest();
                var open = new List<UTKWindowBase>(UTKWindowManager.OpenWindows);
                foreach (var w in open)
                    w.Close();
                DailyRouletteSystem.ResetForTest();
                PlayerStatusEffectSystem.ResetForTest();
                foreach (var go in _spawned)
                    if (go != null)
                        Object.DestroyImmediate(go);
                _spawned.Clear();
            }
            finally
            {
                // UTKWindowManager.Ensure() 잔재 정리 — 254 선례(Updater GameObject + static 참조 해제).
                var field = typeof(UTKWindowManager).GetField("_updater", BindingFlags.NonPublic | BindingFlags.Static);
                if (field != null)
                {
                    var updater = field.GetValue(null) as Component;
                    field.SetValue(null, null);
                    if (updater != null)
                        Object.DestroyImmediate(updater.gameObject);
                }
                LogAssert.ignoreFailingMessages = _prevIgnoreFailingMessages;
            }
        }

        private DailyRouletteUTK NewWidget()
        {
            DailyRouletteUTK.ResetForTest();   // 이전 인스턴스/구독 정리 후 신규 생성
            DailyRouletteUTK.Ensure();
            return DailyRouletteUTK.InstanceForTest;
        }

        private DailyRouletteSystem NewSystem()
        {
            var go = new GameObject("Roulette258_System");
            _spawned.Add(go);
            return go.AddComponent<DailyRouletteSystem>();   // EditMode — Awake 미호출 규약
        }

        private DailyRouletteSystem NewSystemWithTimeManager(out TimeManager tm)
        {
            var sys = NewSystem();
            tm = TimeManager.Instance != null ? TimeManager.Instance : TimeManager.GetOrCreate();
            if (tm.gameObject.name == "[TimeManager]" && !_spawned.Contains(tm.gameObject))
                _spawned.Add(tm.gameObject);   // 테스트가 만든 TimeManager만 정리 대상
            return sys;
        }

        // ── 핀 1. 로스터 칩 14종 색 원장 — 칩 배경 = StatusEffectVocabulary.EffectColor(id) α0.80 + 라벨 위임 ──

        [Test]
        public void Pin1_RosterChips_Palette_ChipBackgroundsConsumeEffectColor()
        {
            var w = NewWidget();
            for (int i = 0; i < 14; i++)
            {
                var chip = w.ChipForTest(i);
                Assert.That(chip, Is.Not.Null, $"칩 {i} 존재.");
                var baseColor = StatusEffectVocabulary.EffectColor((StatusEffectId)i);
                var expected = new Color(baseColor.r, baseColor.g, baseColor.b, DailyRouletteUTK.RosterChipAlpha);
                Assert.That(chip.style.backgroundColor.value, Is.EqualTo(expected),
                    $"[258차 v2] 칩 {i}({(StatusEffectId)i}) 배경 = 어휘 원장 색 α0.80 단일 소스.");
                Assert.That(chip.style.width.value.value, Is.EqualTo(54f).Within(1e-4),
                    "[258차 v2] 칩 폭 54(349:265 — 7열 그리드).");
                var label = chip.Q<Label>();
                Assert.That(label, Is.Not.Null, $"칩 {i} 라벨 존재.");
                Assert.That(label.text, Is.EqualTo(StatusEffectBarUTK.DisplayName((StatusEffectId)i)),
                    "[258차 v2] 칩 라벨 = DisplayName 원장 위임(라벨 복제 금지).");
                Assert.That(label.style.fontSize.value.value, Is.EqualTo(11f).Within(1e-4),
                    "[258차 v2] 칩 라벨 11px(349:325~338).");
            }
            string widget = Read("Assets/Scripts/UI/Toolkit/DailyRouletteUTK.cs");
            Assert.That(widget, Does.Contain("StatusEffectVocabulary.EffectColor(id)"),
                "[258차] 칩/릴 칸 배경색 소비 소스핀(257차 어휘 원장 — 257Tests:176 선례).");
        }

        // ── 핀 2. 심볼 도형 동일성 — BuildGlyphWithColor 위임(로직 복제 없음) ──

        [Test]
        public void Pin2_GlyphDelegation_BuildGlyphWithColor_ReusesBarGlyphs()
        {
            string bar = Read("Assets/Scripts/UI/Toolkit/StatusEffectBarUTK.cs");
            Assert.That(bar, Does.Contain("internal static VisualElement BuildGlyphWithColor(StatusEffectId id, Color c)"),
                "[258차] 색 주입 위임 오버로드 존재(2점 변경).");
            Assert.That(bar, Does.Contain("internal static VisualElement BuildGlyph(StatusEffectId id)"),
                "[258차] BuildGlyph 가시성 internal(1점 변경).");

            // 14종 BuildXxxGlyph(c) 재호출 — 위임 계약(도형 본체 단일 소스)
            string[] builders =
            {
                "BuildBleedingGlyph(c)", "BuildPoisoningGlyph(c)", "BuildSlownessGlyph(c)",
                "BuildExhaustionGlyph(c)", "BuildFractureGlyph(c)", "BuildDazeGlyph(c)",
                "BuildHungerGlyph(c)", "BuildBurnGlyph(c)", "BuildHypothermiaGlyph(c)",
                "BuildTerrorGlyph(c)", "BuildInfectionGlyph(c)", "BuildWeakenGlyph(c)",
                "BuildDrunkennessGlyph(c)", "BuildBrittleDefenseGlyph(c)"
            };
            foreach (var b in builders)
                Assert.That(bar, Does.Contain(b), $"[258차] BuildGlyphWithColor → {b} 위임.");

            // 도형 헬퍼 단일 소스 — 복제 금지(선언 각 1회)
            Assert.That(CountOf(bar, "private static VisualElement Rect("), Is.EqualTo(1),
                "[258차] Rect 헬퍼 복제 없음.");
            Assert.That(CountOf(bar, "private static VisualElement Circle("), Is.EqualTo(1),
                "[258차] Circle 헬퍼 복제 없음.");
            Assert.That(CountOf(bar, "private static VisualElement GlyphHost("), Is.EqualTo(1),
                "[258차] GlyphHost 복제 없음.");

            // 위젯은 개별 빌더 직접 호출 우회 금지 — BuildGlyphWithColor 위임만(릴 밴드/로스터 칩/당첨 윈바 3경로)
            string widget = Read("Assets/Scripts/UI/Toolkit/DailyRouletteUTK.cs");
            Assert.That(widget, Does.Contain("StatusEffectBarUTK.BuildGlyphWithColor(id, Color.white)"),
                "[258차 v2] 릴 칸/로스터 칩 심볼 = 바 절차 글리프 위임(흰색 렌더).");
            Assert.That(widget, Does.Contain("StatusEffectBarUTK.BuildGlyphWithColor(result, Color.white)"),
                "[258차 v2] 당첨 윈바 심볼 = 동일 위임 경로.");
            foreach (var b in builders)
                Assert.That(widget, Does.Not.Contain(b.Substring(0, b.Length - 3)),
                    "[258차] 위젯의 개별 글리프 빌더 직접 호출 없음(위임 경로 강제).");
        }

        // ── 핀 3. 스크롤 감속 상수 + 진행 곡선 ──

        [Test]
        public void Pin3_ScrollConstants_DecelCurve_Pinned()
        {
            string src = Read("Assets/Scripts/UI/Toolkit/DailyRouletteUTK.cs");
            Assert.That(src, Does.Contain("SpinDurationSeconds = 2.8f"),
                "[258차] 감속 정지 2.5~3초 계약(스펙 부록) — 2.8s 채택.");
            Assert.That(src, Does.Contain("SpinDecelExponent = 3f"),
                "[258차] 지수 감속 지수 3(ease-out).");
            Assert.That(src, Does.Contain("SpinFullLoops = 2"),
                "[258차 v2] 정지 랩 정렬 완회 루프 수.");
            Assert.That(src, Does.Contain("CellPitch = 113f"),
                "[258차 v2] 칸 피치 113 = 106 + 간격 7.");
            Assert.That(src, Does.Contain("CellHeight = 106f"),
                "[258차 v2] 칸 높이 106 = 중앙 윈바 높이.");

            Assert.That(DailyRouletteUTK.CellHeight, Is.EqualTo(106f));
            Assert.That(DailyRouletteUTK.CellPitch, Is.EqualTo(113f));
            Assert.That(DailyRouletteUTK.ReelLoopPx, Is.EqualTo(14f * 113f).Within(1e-3), "루프 길이 = 14칸 × 피치.");
            Assert.That(DailyRouletteUTK.BandHeightPx,
                Is.EqualTo((DailyRouletteUTK.SpinFullLoops + 3) * DailyRouletteUTK.ReelLoopPx).Within(1e-3),
                "밴드 높이 = (완회+3)루프 — 커버리지 여유 포함.");

            Assert.That(DailyRouletteUTK.SpinProgress(0f), Is.EqualTo(0f).Within(1e-6), "t=0 → 0.");
            Assert.That(DailyRouletteUTK.SpinProgress(1f), Is.EqualTo(1f).Within(1e-6), "t=1 → 1(정확 정지).");
            Assert.That(DailyRouletteUTK.SpinProgress(0.5f),
                Is.EqualTo(1f - Mathf.Pow(0.5f, 3f)).Within(1e-6), "중간 진행 = 감속 곡선값(0.875).");
            float prev = -1f;
            for (int i = 0; i <= 10; i++)
            {
                float p = DailyRouletteUTK.SpinProgress(i / 10f);
                Assert.That(p, Is.GreaterThanOrEqualTo(prev), "단조 증가(감속 없는 역주행 금지).");
                prev = p;
            }
            Assert.That(DailyRouletteUTK.SpinProgress(-0.5f), Is.EqualTo(0f).Within(1e-6), "음수 클램프.");
            Assert.That(DailyRouletteUTK.SpinProgress(2f), Is.EqualTo(1f).Within(1e-6), "초과 클램프.");
        }

        // ── 핀 4. 릴 밴드 수렴(윈바 랩 정렬) + 뷰포트 커버리지 + 팝아웃 기하 ──

        [Test]
        public void Pin4_ReelConvergence_AllCellsLandUnderWinBar()
        {
            for (int i = 0; i < 14; i++)
            {
                float final = DailyRouletteUTK.FinalBandTopPx(i);
                Assert.That(DailyRouletteUTK.CenterCellIndexAt(final), Is.EqualTo(i),
                    $"[258차 v2] 칸 {i}({(StatusEffectId)i}) 정지 top → 중앙 윈바 수렴.");
                float start = DailyRouletteUTK.StartBandTopPx(i);
                Assert.That(final - start, Is.EqualTo(DailyRouletteUTK.SpinFullLoops * DailyRouletteUTK.ReelLoopPx).Within(1e-3),
                    $"칸 {i} 스크롤 거리 = 완회 루프 길이.");
                Assert.That(start, Is.LessThan(final), "아래 방향 스크롤(밴드 top 증가 — 시작 < 정지).");
            }
            // 칸 index 단조 — 피치 균등 배치(원장 순서 = 밴드 순서).
            for (int i = 1; i < 14; i++)
            {
                Assert.That(DailyRouletteUTK.FinalBandTopPx(i), Is.LessThan(DailyRouletteUTK.FinalBandTopPx(i - 1)),
                    "칸 index 증가 → 정지 top 감소(윈바 중앙 정렬 기하상 역방향 — 역전 금지).");
                Assert.That(DailyRouletteUTK.FinalBandTopPx(i - 1) - DailyRouletteUTK.FinalBandTopPx(i),
                    Is.EqualTo(DailyRouletteUTK.ReelLoopPx / DailyRouletteUTK.CellCount).Within(1e-3),
                    "칸 피치 균등 = 루프 길이 ÷ 14.");
            }
        }

        [Test]
        public void Pin4_BandCoverage_ViewportAlwaysCovered()
        {
            Assert.That(DailyRouletteUTK.BandLoopCount, Is.EqualTo(DailyRouletteUTK.SpinFullLoops + 3),
                "[258차 v2] 밴드 루프 = 완회 2 + 상하 여유 3.");
            for (int i = 0; i < 14; i++)
            {
                float start = DailyRouletteUTK.StartBandTopPx(i);
                float final = DailyRouletteUTK.FinalBandTopPx(i);
                Assert.That(start + DailyRouletteUTK.BandHeightPx, Is.GreaterThanOrEqualTo(332f),
                    $"칸 {i} 스크롤 시작점에서 밴드가 뷰포트 하단(332)까지 덮는다(빈 표시창 금지).");
                Assert.That(final, Is.LessThanOrEqualTo(0f),
                    $"칸 {i} 정지점에서 밴드가 뷰포트 상단(0) 이전에서 시작(빈 표시창 금지).");
            }
        }

        [Test]
        public void Pin4_ReelGeometry_PopOutWinBar_FitsThreeCells()
        {
            string src = Read("Assets/Scripts/UI/Toolkit/DailyRouletteUTK.cs");
            Assert.That(src, Does.Contain("RecessPanelW = 250f"), "[258차 v2] 오목 패널 250×344(349:214).");
            Assert.That(src, Does.Contain("RecessPanelH = 344f"), "[258차 v2] 오목 패널 높이.");
            Assert.That(src, Does.Contain("HousingW = 210f"), "[258차 v2] 하우징 210×332 건메탈(349:215).");
            Assert.That(src, Does.Contain("HousingH = 332f"), "[258차 v2] 하우징 높이.");
            Assert.That(src, Does.Contain("WinBarW = 260f"), "[258차 v2] 윈바 260×106 팝아웃(349:252).");
            Assert.That(src, Does.Contain("WinBarH = 106f"), "[258차 v2] 윈바 높이.");
            Assert.That(src, Does.Contain("WinBarOverhang = 25f"), "[258차 v2] 하우징 양측 ~25px 돌출.");

            Assert.That(332f, Is.EqualTo(3f * DailyRouletteUTK.CellHeight + 2f * 7f).Within(1e-3),
                "하우징 332 = 3칸(3×106) + 2간격(2×7) — 3칸 정확히 수납.");
            Assert.That(260f, Is.EqualTo(210f + 2f * DailyRouletteUTK.WinBarOverhang).Within(1e-3),
                "윈바 260 = 하우징 210 + 양측 25 돌출.");
            Assert.That(DailyRouletteUTK.ViewportCenterY, Is.EqualTo(166f).Within(1e-3),
                "뷰포트 중앙 = 하우징 정중앙(중앙 윈바 위치).");

            var w = NewWidget();
            Assert.That(w.BandForTest, Is.Not.Null, "릴 밴드 존재.");
            Assert.That(w.BandForTest.childCount, Is.EqualTo(DailyRouletteUTK.BandLoopCount * DailyRouletteUTK.CellCount),
                "밴드 칸 수 = 루프 × 14.");
            Assert.That(w.BandForTest[0].name, Does.EndWith("Bleeding"), "밴드 k=0 = 원장 첫 칸(출혈).");
            Assert.That(w.BandForTest[15].name, Does.EndWith("Poisoning"), "밴드 k=15 = id 1(중독) — k%14 원장 순서.");
            Assert.That(w.WinBarForTest.style.width.value.value, Is.EqualTo(260f).Within(1e-3), "윈바 폭 260.");
            Assert.That(w.WinBarForTest.style.height.value.value, Is.EqualTo(106f).Within(1e-3), "윈바 높이 106.");
            Assert.That(w.WinBarForTest.style.left.value.value, Is.EqualTo(5f).Within(1e-3),
                "윈바 left = 하우징(30) - 25 돌출 — 팝아웃 배치.");
        }

        // ── 핀 5. 배선 — 구독/통보 소스핀 + 이벤트 동작(개방·자동 개시·폴백·결과확정 적용) ──

        [Test]
        public void Pin5_Wiring_SourcePins()
        {
            string widget = Read("Assets/Scripts/UI/Toolkit/DailyRouletteUTK.cs");
            Assert.That(widget, Does.Contain("DailyRouletteSystem.OnRouletteStarted += OnRouletteStarted"),
                "[258차] 시스템 발화 구독(UI→Systems 단방향).");
            Assert.That(widget, Does.Contain("DailyRouletteSystem.NotifyRouletteFinished(_pendingResult.Value)"),
                "[258차] 연출 종료 통보 호출.");

            // 창 크롬 — 글래스 공용 토큰(불투명 패널 금지)
            Assert.That(widget, Does.Contain("UTKTheme.GlassPanelFill"), "[258차] 본체 글래스 #161B22@0.702.");
            Assert.That(widget, Does.Contain("UTKTheme.GlassRadius"), "[258차] 코너 반경 14.4 공용 토큰.");

            // 슬롯 v2 확정 — 조작 버튼/개시 오버레이 전면 삭제, 자동 개시만
            Assert.That(widget, Does.Not.Contain("추첨 시작"), "[258차 v2] 개시 오버레이 문구 삭제.");
            Assert.That(widget, Does.Not.Contain("new Button("), "[258차 v2] 조작 버튼 없음(자동 개시·자동 연출만).");
            Assert.That(widget, Does.Not.Contain("저주"), "[258차] 원인 규정 문구 금지.");
            Assert.That(widget, Does.Not.Contain("9시"), "[258차] 발동 시각 문구 금지.");

            // 라벨 단일 소스 — 어휘 원장에 한글명 표 추가 금지 → DisplayName 위임
            Assert.That(widget, Does.Contain("StatusEffectBarUTK.DisplayName(result)"),
                "[258차] 결과 한글명 = 315차 바 라벨 선례 위임.");
        }

        [Test]
        public void Pin5_Wiring_EventOpensWindow_InWaitingState()
        {
            var w = NewWidget();
            var sys = NewSystem();
            Assert.That(w.IsOpen, Is.False, "초기 비개방.");

            sys.StartRoulette(StatusEffectId.Poisoning);   // 발화 — 위젯 구독 경유
            Assert.That(w.IsOpen, Is.True, "[258차] 발화 수신 → 창 개방(Show/Register 배타 경로).");
            Assert.That(w.StateForTest, Is.EqualTo(DailyRouletteUTK.SpinState.Waiting), "대기 상태 진입.");
            Assert.That(w.PendingResultForTest, Is.EqualTo(StatusEffectId.Poisoning), "선정 결과 보관.");
            Assert.That(w.GhostOverlayForTest.style.display.value, Is.EqualTo(DisplayStyle.None),
                "대기 중 잔상 오버레이 숨김.");
            Assert.That(w.AppliedBandTopForTest, Is.EqualTo(DailyRouletteUTK.StartBandTopPx(1)).Within(1e-3),
                "[258차 v2] 대기 밴드 = 스크롤 시작 위치(완회 2루프 위).");
            Assert.That(PlayerStatusEffectSystem.HasEffect(StatusEffectId.Poisoning), Is.False,
                "발화만으로는 미적용 — 연출 종료 후 적용 계약.");
        }

        [Test]
        public void Pin5_Wiring_EarlyClose_FallbackNotifies_AndApplies()
        {
            var w = NewWidget();
            var sys = NewSystem();
            sys.StartRoulette(StatusEffectId.Slowness);

            w.Hide();   // 대기 중 조기 닫힘
            Assert.That(PlayerStatusEffectSystem.HasEffect(StatusEffectId.Slowness), Is.True,
                "[258차] 조기 닫힘 폴백 — NotifyFinishedOnce → 시스템 AddEffect 수렴(효과 누락 방지).");
            Assert.That(PlayerStatusEffectSystem.GetDurationSeconds(StatusEffectId.Slowness),
                Is.EqualTo(DailyRouletteSystem.RouletteDurationSeconds).Within(1e-4), "표 지속시간 적용.");
        }

        [Test]
        public void Pin5_Wiring_ScrollCompletes_ResultState_WinBarRoster_Apply()
        {
            var w = NewWidget();
            var sys = NewSystem();
            sys.StartRoulette(StatusEffectId.Daze);   // 칸 index 5

            w.StartSpinForTest();
            Assert.That(w.StateForTest, Is.EqualTo(DailyRouletteUTK.SpinState.Spinning), "회전중 진입.");
            Assert.That(w.GhostOverlayForTest.style.display.value, Is.EqualTo(DisplayStyle.Flex),
                "[258차 v2] 스크롤 중 잔상 오버레이 표시(위아래 흐림 근사).");

            w.AdvanceSpinForTest(1.4f);   // 중간 — 감속 곡선 구간
            float start = DailyRouletteUTK.StartBandTopPx(5);
            float final = DailyRouletteUTK.FinalBandTopPx(5);
            Assert.That(w.AppliedBandTopForTest, Is.GreaterThan(start), "중간 top은 시작 위치 이후(아래 방향 스크롤).");
            Assert.That(w.AppliedBandTopForTest, Is.LessThan(final), "중간 top은 최종 위치 미도달(수렴 연출).");

            w.AdvanceSpinForTest(DailyRouletteUTK.SpinDurationSeconds);   // 완주
            Assert.That(w.StateForTest, Is.EqualTo(DailyRouletteUTK.SpinState.Result), "결과확정 진입.");
            Assert.That(w.AppliedBandTopForTest, Is.EqualTo(final).Within(1e-3),
                "[258차 v2] 최종 top = 윈바 랩 정렬값(정지 칸 = 결과).");
            Assert.That(DailyRouletteUTK.CenterCellIndexAt(w.AppliedBandTopForTest), Is.EqualTo(5),
                "정지 top에서 중앙 윈바에 걸린 칸 = 결과(혼탁).");
            Assert.That(w.GhostOverlayForTest.style.display.value, Is.EqualTo(DisplayStyle.None),
                "정지 시 잔상 오버레이 숨김.");
            Assert.That(w.ResultLabelForTest.text, Is.EqualTo("혼탁"),
                "[258차] 결과명 = DisplayName 원장 위임 표기.");
            Assert.That(w.ResultLabelForTest.style.display.value, Is.EqualTo(DisplayStyle.Flex),
                "결과 배너 라벨 표시.");
            Assert.That(w.WinGlowForTest.style.display.value, Is.EqualTo(DisplayStyle.Flex),
                "[258차 v2] 윈바 글로우 표시(중앙 윈바 하이라이트).");
            var chip = w.ChipForTest(5);
            Assert.That(chip.style.backgroundColor.value.a, Is.EqualTo(1f).Within(1e-4),
                "[258차 v2] 당첨 칩 = 전면 농도(α1.0 — 349:265).");
            Assert.That(chip.style.borderLeftWidth.value, Is.EqualTo(2f).Within(1e-4),
                "[258차 v2] 당첨 칩 = #F0F6FC 보더 w2(중앙 윈바와 동일 처리).");
            Assert.That(w.ChipForTest(6).style.backgroundColor.value.a, Is.EqualTo(0.80f).Within(1e-4),
                "[258차 v2] 미당첨 칩은 α0.80 유지.");
            Assert.That(PlayerStatusEffectSystem.HasEffect(StatusEffectId.Daze), Is.True,
                "[258차] 연출 종료 → NotifyRouletteFinished → AddEffect 적용.");
            Assert.That(PlayerStatusEffectSystem.GetDurationSeconds(StatusEffectId.Daze),
                Is.EqualTo(DailyRouletteSystem.RouletteDurationSeconds).Within(1e-4), "표 지속시간 적용.");
        }

        // ── 핀 6. 시스템 동작 — 발동/가드/스킵/균등 풀/AddEffect 연결 ──

        [Test]
        public void Pin6_System_HourNine_Triggers_OncePerDay_GuardBlocksSameDay()
        {
            var sys = NewSystem();
            int fired = 0;
            StatusEffectId got = default;
            System.Action<StatusEffectId> handler = r => { fired++; got = r; };
            DailyRouletteSystem.OnRouletteStarted += handler;

            sys.HandleTimeChanged(8, 59);
            Assert.That(fired, Is.EqualTo(0), "8시 — 무발동.");
            sys.HandleTimeChanged(9, 0);
            Assert.That(fired, Is.EqualTo(1), "[258차] 9시 최초 도달 — 발동.");
            Assert.That(System.Array.IndexOf(DailyRouletteSystem.RoulettePool, got), Is.GreaterThanOrEqualTo(0),
                "선정 결과 = 14종 풀 원소.");
            sys.HandleTimeChanged(9, 30);
            sys.HandleTimeChanged(9, 59);
            Assert.That(fired, Is.EqualTo(1), "[258차] 1일 1회 가드 — 같은 날 9시대 재도달 무발동.");
            sys.HandleTimeChanged(10, 0);
            Assert.That(fired, Is.EqualTo(1), "10시 — 무발동.");
        }

        [Test]
        public void Pin6_System_SkippedNine_NoTrigger_UntilNextDayNine()
        {
            var sys = NewSystemWithTimeManager(out var tm);
            int fired = 0;
            DailyRouletteSystem.OnRouletteStarted += _ => fired++;

            sys.HandleTimeChanged(8, 0);    // 당일 오전 — 무발동
            sys.HandleTimeChanged(10, 0);   // 9시 스킵 경과 — 무발동
            Assert.That(fired, Is.EqualTo(0), "[258차] 9시 도달 없이 통과 — 당일 무발동(스킵 낙오 없음).");

            tm.GameTime += 86400f;          // 다음 날로 진행(CurrentDay +1 — 공개 API)
            sys.HandleTimeChanged(10, 0);   // 다음 날 10시 — 여전히 무발동
            Assert.That(fired, Is.EqualTo(0), "스킵된 날 보상/소급 없음.");

            sys.HandleTimeChanged(9, 0);    // 다음 날 9시 최초 도달 — 발동
            Assert.That(fired, Is.EqualTo(1), "[258차] 이후 최초 hour==9 도달에서 발동.");
        }

        [Test]
        public void Pin6_System_Pool_FourteenUniformDistinct_PurePick()
        {
            var pool = DailyRouletteSystem.RoulettePool;
            Assert.That(pool.Length, Is.EqualTo(14), "14종 풀.");
            Assert.That(new HashSet<StatusEffectId>(pool).Count, Is.EqualTo(14),
                "[258차] 14종 전부 상이 — 균등 확률 구성 보장.");
            for (int i = 0; i < 14; i++)
                Assert.That((int)pool[i], Is.EqualTo(i), "풀 순서 = StatusEffectId 원장 순서(릴 밴드 칸 정렬 계약).");

            var picked = new HashSet<StatusEffectId>();
            for (int i = 0; i < 14; i++)
                picked.Add(DailyRouletteSystem.PickResult(i));
            Assert.That(picked.Count, Is.EqualTo(14), "roll 0..13 → 14종 전부 커버.");
            Assert.That(DailyRouletteSystem.PickResult(-1), Is.EqualTo(DailyRouletteSystem.PickResult(13)),
                "음수 roll 랩 안전.");
            Assert.That(DailyRouletteSystem.PickResult(14), Is.EqualTo(DailyRouletteSystem.PickResult(0)),
                "초과 roll 랩 안전.");
        }

        [Test]
        public void Pin6_System_DurationTable_Uniform600()
        {
            string src = Read("Assets/Scripts/Systems/DailyRouletteSystem.cs");
            Assert.That(src, Does.Contain("RouletteDurationSeconds = 600f"),
                "[258차] 기본 균일 600초 실시간(스펙 §C-1).");
            foreach (StatusEffectId id in System.Enum.GetValues(typeof(StatusEffectId)))
                Assert.That(DailyRouletteSystem.DurationOf(id), Is.EqualTo(600f).Within(1e-4),
                    $"{id} 지속 = 균일 표값.");
        }

        [Test]
        public void Pin6_System_NotifyFinished_AppliesEffect_StrayGuards()
        {
            var sys = NewSystem();
            sys.StartRoulette(StatusEffectId.Burn);
            Assert.That(PlayerStatusEffectSystem.HasEffect(StatusEffectId.Burn), Is.False,
                "발화만으로는 미적용 — 통보 후 적용 계약.");

            DailyRouletteSystem.NotifyRouletteFinished(StatusEffectId.Burn);
            Assert.That(PlayerStatusEffectSystem.HasEffect(StatusEffectId.Burn), Is.True,
                "[258차] 통보 → PlayerStatusEffectSystem.AddEffect 연결.");
            Assert.That(PlayerStatusEffectSystem.GetDurationSeconds(StatusEffectId.Burn),
                Is.EqualTo(600f).Within(1e-4), "표 지속시간(600초).");

            DailyRouletteSystem.NotifyRouletteFinished(StatusEffectId.Burn);   // 이중 통보
            DailyRouletteSystem.NotifyRouletteFinished(StatusEffectId.Daze);   // 불일치 통보
            Assert.That(PlayerStatusEffectSystem.HasEffect(StatusEffectId.Daze), Is.False,
                "[258차] 이중/불일치 통보 무시(방어 가드).");
        }

        [Test]
        public void Pin6_System_SourcePins_SchedulerWiring_AndMarker()
        {
            string src = Read("Assets/Scripts/Systems/DailyRouletteSystem.cs");
            Assert.That(src, Does.Contain("OnTimeChanged += HandleTimeChanged"),
                "[258차] TimeManager 이벤트 구독(TimeOfDayEffects 선례).");
            Assert.That(src, Does.Contain("OnTimeChanged -= HandleTimeChanged"),
                "[258차] OnDestroy 해지(선례 대칭).");
            Assert.That(src, Does.Contain("hour != RouletteTriggerHour"), "[258차] 발동 시각 게이트.");
            Assert.That(src, Does.Contain("if (day == _lastTriggeredDay)"), "[258차] 일차 식별자 가드(1일 1회).");
            Assert.That(src, Does.Contain("UnityEngine.Random.Range(0, RoulettePool.Length)"),
                "[258차] 런타임 롤 = UnityEngine.Random 관행(WorldEventManager 선례).");
            Assert.That(src, Does.Contain("[258차][Roulette] day="), "[258차] 마커 로그 원장(발동 1행).");
            Assert.That(src, Does.Contain("PlayerStatusEffectSystem.AddEffect(result, DurationOf(result))"),
                "[258차] 적용 경로 원장.");
            Assert.That(src, Does.Contain("[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]"),
                "[258차] 자가부트 — 씬 배선 불필요(PlayerStatusEffectSystem 선례).");
            Assert.That(src, Does.Not.Contain("ProjectName.UI"),
                "[258차] Systems→UI 참조 금지(asmdef 방향 계약).");
        }
    }
}
