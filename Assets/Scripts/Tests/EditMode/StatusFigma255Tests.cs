using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using ProjectName.UI.Toolkit;
using UnityEngine;
using UnityEngine.UIElements;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [255차 P5-STATUS] StatusWindowUTK — Figma 83:4/84:4 섹션 기하 정합 + 가독성 수리 계약.
    /// 진실원: docs/figma_gap_255/truth-values.md §5 (83:4 CharacterStatusPanel 576×936 · 84:4 조합 + EquipmentPanel 531.6×936).
    /// [274차 D] 진실원 갱신 — docs/274_STATUS_FIGMA_DIGEST.txt(단일 진실): 제목 fs24/700(83:21·103·84:175)·
    /// 부제 fs13.2/500(83:22·104·84:176) 원장 복원(255차 22/14.4 편차는 사용자 근거 부재로 원장 복원).
    /// 가독성 기준: 플루언트 토큰(제목 24/부제 13.2/버튼 15.6[면제 — 원장 텍스트 fs 부재]/푸터 12) + §5 텍스트 높이 역산.
    /// 표시 로직 무손상 계약(20행) 하 — 본 테스트는 스타일 수치 핀 전용이며 P키 토글·route 전환 로직을 건드리지 않는다.
    /// </summary>
    public class StatusFigma255Tests
    {
        private const string WinSrc = "Assets/Scripts/UI/Toolkit/StatusWindowUTK.cs";

        private static StatusWindowUTK CreateCompositionWindow()
        {
            // P키 84:4 조합 route 인스턴스(비-statusOnly) — private 오너 생성자 유지 계약.
            ConstructorInfo constructor = typeof(StatusWindowUTK).GetConstructor(
                BindingFlags.Instance | BindingFlags.NonPublic, null, System.Type.EmptyTypes, null);
            Assert.That(constructor, Is.Not.Null, "StatusWindowUTK must retain its private owner constructor.");
            return (StatusWindowUTK)constructor.Invoke(null);
        }

        // ── ① 상수 핀 — Figma §5 진실치 1:1 ─────────────────────────────────
        [Test]
        public void Figma255Constants_MatchTruthValues()
        {
            // 83:4 CharacterStatusPanel 576×936 섹션
            Assert.AreEqual(84f, StatusWindowUTK.Figma255.IdentityHeight);        // Identity 528×84
            Assert.AreEqual(312f, StatusWindowUTK.Figma255.PortraitHeight);       // Portrait 528×312
            Assert.AreEqual(174.4f, StatusWindowUTK.Figma255.StatsHeight);        // Stats 528×174.4
            Assert.AreEqual(145.6f, StatusWindowUTK.Figma255.StatsInnerHeight);   // LevelBlock/CoreStatsGrid 145.6
            Assert.AreEqual(120f, StatusWindowUTK.Figma255.LevelBlockWidth);      // LevelBlock 120×145.6
            Assert.AreEqual(360f, StatusWindowUTK.Figma255.CoreStatsGridWidth);   // CoreStatsGrid 360×145.6
            Assert.AreEqual(22f, StatusWindowUTK.Figma255.StatsRowHeight);        // 그리드 행 22
            Assert.AreEqual(528f, StatusWindowUTK.Figma255.SpecialStatsWidth);    // SpecialStats 528×157
            Assert.AreEqual(157f, StatusWindowUTK.Figma255.SpecialStatsHeight);
            // 84:4 조합 route Stats 분기
            Assert.AreEqual(157.8f, StatusWindowUTK.Figma255.CompStatsHeight);    // 84:4 Stats 528×157.8
            Assert.AreEqual(104.4f, StatusWindowUTK.Figma255.CompStatsGridHeight);// StatsGrid 360×104.4
            Assert.AreEqual(26.1f, StatusWindowUTK.Figma255.CompStatsRowHeight);  // 104.4/4 — 구분선 없음
            // 가독성 플루언트 토큰 — [274차 D] 원장 복원(제목 24/부제 13.2 = digest fs24.0/700·fs13.2/500)
            Assert.AreEqual(24f, StatusWindowUTK.Figma255.FontTitleFluent);       // [274차 D] 22→24 원장 복원 — digest 83:21·103·84:175
            Assert.AreEqual(13.2f, StatusWindowUTK.Figma255.FontSubtitleFluent);  // [274차 D] 14.4→13.2 원장 복원 — digest 83:22·104·84:176
            Assert.AreEqual(15.6f, StatusWindowUTK.Figma255.FontButtonFluent);    // [274차 D] 면제 — 원장 CloseBtn 벡터 아이콘, 텍스트 fs 진실치 부재
            Assert.AreEqual(12f, StatusWindowUTK.Figma255.FontFooterFluent);      // digest 83:61·84:138·84:177 fs12.0/400 정합
        }

        // ── ② 기하 파생 정합 — 카드/그리드 합이 Figma 진실치와 닫히는가 ────────
        [Test]
        public void Figma255Geometry_Derivations_CloseOnTruth()
        {
            // [621차] 사용자 지시 여백 통일(14.4 토큰) — specialPad 16.8→14.4(같은 창 identity/stats pad 14.4와 일치)
            const float cardPad = 14.4f, panelPad = 24f, compGap = 19.2f, specialPad = 14.4f;
            // Stats 카드: pad 28.8 + 내부 145.6 = 174.4
            Assert.AreEqual(StatusWindowUTK.Figma255.StatsHeight,
                cardPad * 2f + StatusWindowUTK.Figma255.StatsInnerHeight, 0.01f);
            // CoreStatsGrid 폭 파생: 528 내용폭 = 576 − 패널pad48, − 카드pad28.8, − LevelBlock 120, − gap 19.2
            Assert.AreEqual(StatusWindowUTK.Figma255.CoreStatsGridWidth,
                576f - panelPad * 2f - cardPad * 2f - StatusWindowUTK.Figma255.LevelBlockWidth - compGap, 0.01f);
            // 83:4 그리드 높이: 4행×22 + 구분선 3×(1+9.1×2) = 145.6 (구 9.6 마진은 합 146.8로 이탈 — 수리)
            Assert.AreEqual(StatusWindowUTK.Figma255.StatsInnerHeight,
                4f * StatusWindowUTK.Figma255.StatsRowHeight
                + 3f * (1f + 2f * StatusWindowUTK.Figma255.StatsSepMargin), 0.01f);
            // 84:4 그리드: 행 26.1×4 = 104.4
            Assert.AreEqual(StatusWindowUTK.Figma255.CompStatsGridHeight,
                4f * StatusWindowUTK.Figma255.CompStatsRowHeight, 0.01f);
            // SpecialStats 내부 폭: 528 − pad 28.8 = 499.2 ([621차] 사용자 지시 여백 통일(14.4 토큰) — 구 pad 33.6/494.4(Frame 494.4×17 · Gauge 494.4×36.4) 대체)
            Assert.AreEqual(499.2f, StatusWindowUTK.Figma255.SpecialStatsWidth - specialPad * 2f, 0.01f);
        }

        // ── ③ 가독성 — #8B949E 대비 핀(#161B22 패널 배경, WCAG AA ≥ 4.5) ───────
        [Test]
        public void TextSubContrast_OnPanelBg_AboveWcagAA()
        {
            var textSub = new Color32(0x8B, 0x94, 0x9E, 0xFF);   // 보조텍스트
            var panel = new Color32(0x16, 0x1B, 0x22, 0xFF);      // 창 본체 패널
            float ratio = Contrast(textSub, panel);
            Assert.That(ratio, Is.GreaterThanOrEqualTo(4.5f), "#8B949E on #161B22 must stay above WCAG AA 4.5:1.");
            Assert.That(ratio, Is.EqualTo(5.62f).Within(0.15f), "푸터/라벨 대비 수치 핀 — 토큰 변경 시 계약 재검 필요.");
        }

        // ── ④ 84:4 조합 route — 섹션 기하 인라인 스타일 핀 ────────────────────
        [Test]
        public void CompositionSections_FigmaGeometryPins()
        {
            StatusWindowUTK host = CreateCompositionWindow();
            try
            {
                VisualElement status = host.Q<VisualElement>("CharacterStatusPanel");
                Assert.That(status, Is.Not.Null);

                // Identity 528×84 · Portrait 528×312 (83:4 구조 — 조합 route 유지)
                Assert.AreEqual(StatusWindowUTK.Figma255.IdentityHeight, PinnedHeight(status.Q<VisualElement>("CharacterIdentitySection")), "Identity");
                Assert.AreEqual(StatusWindowUTK.Figma255.PortraitHeight, PinnedHeight(status.Q<VisualElement>("Viewport")), "Portrait");

                // 84:4 Stats — 528×157.8 · StatsGrid 360×104.4 · 행 피치 26.1·구분선 없음
                VisualElement stats = status.Q<VisualElement>("StatsSection");
                Assert.That(stats, Is.Not.Null);
                Assert.AreEqual(StatusWindowUTK.Figma255.CompStatsHeight, PinnedHeight(stats), "84:4 Stats height");
                VisualElement grid = stats.Q<VisualElement>("CoreStatsGrid");
                Assert.AreEqual(StatusWindowUTK.Figma255.CompStatsGridHeight, PinnedHeight(grid), "84:4 StatsGrid height");
                VisualElement levelBlock = stats.Q<VisualElement>("LevelBlock");
                Assert.That(levelBlock, Is.Not.Null);
                Assert.That(levelBlock.style.height.keyword, Is.EqualTo(StyleKeyword.Auto), "84:4 LevelBlock은 카드 내부 높이 스트레치.");
                var rows = new List<VisualElement>();
                grid.Query(className: "core-stat-row").ForEach(rows.Add);
                Assert.That(rows.Count, Is.EqualTo(4));
                Assert.AreEqual(StatusWindowUTK.Figma255.CompStatsRowHeight, PinnedHeight(rows[0]), "84:4 그리드 행 높이");
                var seps = new List<VisualElement>();
                grid.Query(className: "core-stat-sep").ForEach(seps.Add);
                Assert.That(seps.Count, Is.EqualTo(3));
                Assert.AreEqual(DisplayStyle.None, seps[0].style.display.value, "84:4 그리드 구분선 제거(행 피치 26.1 균일).");

                // SpecialStats 528×157 — 카드 #FFFFFF@0.012 · pad 14.4([621차] 사용자 지시 여백 통일(14.4 토큰) — 구 16.8) · 헤더 17 · 게이지 간격 10.2/7.2
                VisualElement special = status.Q<VisualElement>("SpecialStatsSection");
                Assert.That(special, Is.Not.Null);
                Assert.AreEqual(StatusWindowUTK.Figma255.SpecialStatsWidth, PinnedWidth(special), "SpecialStats 폭(구 494.4 이탈 수리)");
                Assert.AreEqual(StatusWindowUTK.Figma255.SpecialStatsHeight, PinnedHeight(special), "SpecialStats 높이");
                Assert.That(special.style.backgroundColor.value.a, Is.EqualTo(0.012f).Within(0.0005f), "SpecialStats 카드 필");
                Assert.AreEqual(14.4f, special.style.paddingLeft.value.value, "SpecialStats pad");
                Assert.That(special.childCount, Is.EqualTo(4));   // [0]figHeader [1]구타이틀(숨김) [2]게이지1 [3]게이지2
                Assert.AreEqual(17f, PinnedHeight(special[0]), "Frame 499.2×17");
                Assert.AreEqual(10.2f, special[2].style.marginTop.value.value, "헤더→게이지1 간격(구 0 이탈 수리)");
                Assert.AreEqual(7.2f, special[3].style.marginTop.value.value, "게이지 간 간격(구 0 이탈 수리)");
            }
            finally
            {
                host.RemoveFromHierarchy();
            }
        }

        // ── ⑤ 가독성 — 플루언트 토큰 인라인 핀 ──────────────────────────────
        [Test]
        public void CompositionReadability_FluentTokenPins()
        {
            StatusWindowUTK host = CreateCompositionWindow();
            try
            {
                VisualElement status = host.Q<VisualElement>("CharacterStatusPanel");
                Assert.That(status, Is.Not.Null);

                // 제목 24 — [274차 D] 원장 복원(digest fs24.0/700) — "상태 정보"(패널 헤더+컴포지션 타이틀)·"장착 장비"(EP 헤더 — 형제 패널 포함 루트 조회)
                AssertLabels(host, "상태 정보", StatusWindowUTK.Figma255.FontTitleFluent);
                AssertLabels(host, "장착 장비", StatusWindowUTK.Figma255.FontTitleFluent);
                // 부제 13.2 — [274차 D] 원장 복원(digest fs13.2/500)
                AssertLabels(host, "CHARACTER STATUS", StatusWindowUTK.Figma255.FontSubtitleFluent);
                AssertLabels(host, "LOADOUT MATRIX", StatusWindowUTK.Figma255.FontSubtitleFluent);
                // [274차 D] 특수헤더 색 핀 — 좌 #8B949E / 우 #484F58(digest 84:137/138 — statusOnly route [144차 #41]과 정합, comp route 이탈 수리)
                AssertLabelColors(host, "특수 상태 게이지", new Color32(0x8B, 0x94, 0x9E, 0xFF));
                AssertLabelColors(host, "SPECIAL VITALS", new Color32(0x48, 0x4F, 0x58, 0xFF));
                // 버튼 15.6 — 닫기 버튼 전부(구 미지정≈12 이탈 수리)
                var closeButtons = new List<Button>();
                host.Query<Button>("StatusCloseButton").ForEach(closeButtons.Add);
                Assert.That(closeButtons.Count, Is.GreaterThanOrEqualTo(1), "닫기 버튼 트리 유지 계약.");
                foreach (Button close in closeButtons)
                    Assert.AreEqual(StatusWindowUTK.Figma255.FontButtonFluent, close.style.fontSize.value.value, "닫기 버튼 토큰");
                // 푸터 12 — 기존 정합 유지
                AssertLabels(host, "SPECIAL VITALS", StatusWindowUTK.Figma255.FontFooterFluent);
                AssertLabels(host, "SYS_EQ_STABLE", StatusWindowUTK.Figma255.FontFooterFluent);
            }
            finally
            {
                host.RemoveFromHierarchy();
            }
        }

        // ── ⑥ 소스 계약 — 83:4 기본 빌드가 Figma255 상수를 소비하는가 ──────────
        [Test]
        public void BaseBuild_UsesFigma255Constants_SourceContract()
        {
            string src = System.IO.File.ReadAllText(WinSrc);
            // 83:4 섹션 기하 핀(BuildLeftZone)
            StringAssert.Contains("statsRow.style.height = Figma255.StatsHeight;", src);
            StringAssert.Contains("levelBlock.style.height = Figma255.StatsInnerHeight;", src);
            StringAssert.Contains("coreGrid.style.height = Figma255.StatsInnerHeight;", src);
            StringAssert.Contains("hsep.style.marginTop = Figma255.StatsSepMargin;", src);
            StringAssert.Contains("identity.style.height = Figma255.IdentityHeight;", src);
            StringAssert.Contains("viewport.style.height = Figma255.PortraitHeight;", src);
            // 84:4 조합 route 분기 핀
            StringAssert.Contains("compStats.style.height = Figma255.CompStatsHeight;", src);
            StringAssert.Contains("compGrid.style.height = Figma255.CompStatsGridHeight;", src);
            // 가독성 토큰 소비 — [274차 D] Figma255 상수 경유 계약(원장 24/13.2 복원 후에도 리터럴 인라인 금지)
            StringAssert.Contains("Figma255.FontTitleFluent", src);
            StringAssert.Contains("Figma255.FontSubtitleFluent", src);
            StringAssert.DoesNotContain("MkLabel(\"상태 정보\", 24f,", src);
            StringAssert.DoesNotContain("UTKTheme.FontTitleLarge", src);
            StringAssert.DoesNotContain("UTKTheme.FontSubtitle", src);
        }

        // ── helpers ────────────────────────────────────────────────────────
        private static float PinnedHeight(VisualElement el)
        {
            Assert.That(el, Is.Not.Null);
            Assert.That(el.style.height.keyword, Is.EqualTo(StyleKeyword.Undefined), el.name + " height must be a pinned length.");
            return el.style.height.value.value;
        }

        private static float PinnedWidth(VisualElement el)
        {
            Assert.That(el, Is.Not.Null);
            Assert.That(el.style.width.keyword, Is.EqualTo(StyleKeyword.Undefined), el.name + " width must be a pinned length.");
            return el.style.width.value.value;
        }

        private static void AssertLabels(VisualElement root, string text, float expectedFontSize)
        {
            var labels = new List<Label>();
            root.Query<Label>().ForEach(l => { if (l.text == text) labels.Add(l); });
            Assert.That(labels.Count, Is.GreaterThanOrEqualTo(1), $"'{text}' 라벨 부재 — 트리 계약 훼손.");
            foreach (Label label in labels)
                Assert.AreEqual(expectedFontSize, label.style.fontSize.value.value, $"'{text}' 폰트 크기");
        }

        /// <summary>[274차 D] 라벨 전경색 핀 — digest fill 진실치 1:1 대조용 헬퍼.</summary>
        private static void AssertLabelColors(VisualElement root, string text, Color32 expectedColor)
        {
            var labels = new List<Label>();
            root.Query<Label>().ForEach(l => { if (l.text == text) labels.Add(l); });
            Assert.That(labels.Count, Is.GreaterThanOrEqualTo(1), $"'{text}' 라벨 부재 — 트리 계약 훼손.");
            foreach (Label label in labels)
                Assert.AreEqual((Color)expectedColor, label.style.color.value, $"'{text}' 폰트 색");
        }

        private static float RelativeLuminance(Color32 c)
        {
            float Lin(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * Lin(c.r / 255f) + 0.7152f * Lin(c.g / 255f) + 0.0722f * Lin(c.b / 255f);
        }

        private static float Contrast(Color32 a, Color32 b)
        {
            float l1 = RelativeLuminance(a), l2 = RelativeLuminance(b);
            return (Mathf.Max(l1, l2) + 0.05f) / (Mathf.Min(l1, l2) + 0.05f);
        }
    }
}
