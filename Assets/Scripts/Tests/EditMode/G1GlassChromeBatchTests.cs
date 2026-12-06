using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [251차 G1] 7창 글래스 크롬 배치 계약 테스트 — Figma 83:4/84:4/69:4/70:4/74:4/15:4/93:230
    /// (nodes API 2026-12-03 실측 — 7창 모두 글래스 크롬 이미 착지 확인: StatusWindowUTK·SoldierManagementUTK·
    /// ShopWindowUTK·InventoryWindowUTK·QuestJournalUTK·GuardStatusWindowUTK·LootWindowUTK).
    /// 라인스캔 중심 안전 설계(CraftFxAllBenches241Tests 선례 — SrcPath 상수 + File.ReadAllText + Does.Contain).
    ///
    /// 각 창(T1~T7) 공통 어서션 규약:
    ///  ① [G1-&lt;FigmaID&gt;] 마커 주석 착지(창 한정 글래스 크롬 섹션)
    ///  ② 본체 fill UTKTheme.GlassPanelFill 참조 착지(본체 fill 경유 — ShopWindow는 본체 full-canvas 투명 호스트
    ///     계약 유지 + 신설 ChromeSub 칩으로 대체: "class GlassChrome" 착지로 판정)
    ///  ③ r14.4 — UTKTheme.GlassRadius 참조 착지(ShopWindow는 MakePanel 리터럴 14.4f — GlassRadius 동일값,
    ///     144차 진실치 무수정이라 리터럴 행 착지로 판정)
    ///  ④ 기능 핀 1종 무수정 증명(각 창 특성 토큰 잔존 — 시각 크롬 교체가 기능 로직에 비접촉임을 증명.
    ///     StatusWindowUTK는 UTKTheme.StyleFigmaText 미사용 창 — 로컬 MkLabel 헬퍼, 파일 실측 2026-12-03 →
    ///     특성 핀은 구 본체 fill GitHubDark.Panel 부재 + MkLabel 정의 잔존으로 대체)
    /// 단순 Contains 라인스캔 — 주석행 제외 스캔(CodeLines) 미사용(CraftFxAllBenches241Tests 선례 유지).
    /// 실행 판정은 QA 서브에이전트 증거로 확정(구현 서브에이전트는 Unity 배치를 실행하지 않음).
    /// </summary>
    public class G1GlassChromeBatchTests
    {
        private const string StatusSourcePath = "Assets/Scripts/UI/Toolkit/StatusWindowUTK.cs";
        private const string SoldierSourcePath = "Assets/Scripts/UI/Toolkit/SoldierManagementUTK.cs";
        private const string ShopSourcePath = "Assets/Scripts/UI/Toolkit/ShopWindowUTK.cs";
        private const string InventorySourcePath = "Assets/Scripts/UI/Toolkit/InventoryWindowUTK.cs";
        private const string QuestSourcePath = "Assets/Scripts/UI/Toolkit/QuestJournalUTK.cs";
        private const string GuardStatusSourcePath = "Assets/Scripts/UI/Toolkit/GuardStatusWindowUTK.cs";
        private const string LootSourcePath = "Assets/Scripts/UI/Toolkit/LootWindowUTK.cs";

        // ── T1 · Figma 83:4 — StatusWindowUTK 본체 글래스 + 구 GitHubDark.Panel 완전 교체 ──
        [Test]
        public void G1GlassChrome251_StatusWindow_BodyGlassAndGitHubDarkPanelReplaced()
        {
            string src = System.IO.File.ReadAllText(StatusSourcePath);

            // ① [G1-83:4] 마커 착지 — 본체/타이틀바/닫기버튼 글래스 크롬 섹션
            Assert.That(src, Does.Contain("[G1-83:4]"), "마커 주석 착지");
            // ② 본체 fill #161B22@0.702 — GlassChrome.Body = UTKTheme.GlassPanelFill 경유
            Assert.That(src, Does.Contain("UTKTheme.GlassPanelFill"), "본체 fill — UTKTheme.GlassPanelFill 경유");
            // ③ 본체 r14.4 4면 — UTKTheme.GlassRadius 참조
            Assert.That(src, Does.Contain("UTKTheme.GlassRadius"), "본체 r14.4 — UTKTheme.GlassRadius 참조");
            // ④ 기능 핀 — 구 본체 fill GitHubDark.Panel 잔존 아님(GlassChrome.Body 교체 착지의 반대편 증명.
            //    GitHubDark.PanelSub 잔존과 substring 무관 — 세미콜론까지 핀) + 비크롬 세맨틱 잔존 + 창 고유 라벨 헬퍼 잔존
            Assert.That(src, Does.Not.Contain("GitHubDark.Panel;"), "구 본체 fill GitHubDark.Panel 잔존 아님 — GlassChrome.Body 교체 착지");
            Assert.That(src, Does.Contain("GitHubDark.PanelSub"), "비크롬 세맨틱 GitHubDark.PanelSub 잔존 — 기능 로직 무수정");
            Assert.That(src, Does.Contain("private static Label MkLabel(string text, float size, Color color, TextAnchor align)"),
                "창 고유 텍스트 헬퍼 MkLabel 잔존(UTKTheme.StyleFigmaText 미사용 창 — 특성 핀 대체)");
        }

        // ── T2 · Figma 69:4 — SoldierManagementUTK 본체 글래스 + 명부 헤더 무수정 ──
        [Test]
        public void G1GlassChrome251_SoldierManagement_BodyGlassAndMkPanelHeaderIntact()
        {
            string src = System.IO.File.ReadAllText(SoldierSourcePath);

            // ① [G1-69:4] 마커 착지
            Assert.That(src, Does.Contain("[G1-69:4]"), "마커 주석 착지");
            // ② 본체 fill — UTKTheme.GlassPanelFill 경유
            Assert.That(src, Does.Contain("UTKTheme.GlassPanelFill"), "본체 fill — UTKTheme.GlassPanelFill 경유");
            // ③ 본체 r14.4 4면 — UTKTheme.GlassRadius 참조
            Assert.That(src, Does.Contain("UTKTheme.GlassRadius"), "본체 r14.4 — UTKTheme.GlassRadius 참조");
            // ④ 기능 핀 — MkPanelHeader(부대원 명부/상세 정보/임무 배치 공용 헤더) 잔존
            Assert.That(src, Does.Contain("private static VisualElement MkPanelHeader(string title, string subtitle)"),
                "기능 핀 — MkPanelHeader 정의 잔존(명부 헤더 무수정)");
        }

        // ── T3 · Figma 74:4 — ShopWindowUTK 투명 호스트 계약 유지 + 신설 GlassChrome 칩 ──
        [Test]
        public void G1GlassChrome251_ShopWindow_GlassChromeChipAndPanelTruthIntact()
        {
            string src = System.IO.File.ReadAllText(ShopSourcePath);

            // ① [G1-74:4] 마커 착지
            Assert.That(src, Does.Contain("[G1-74:4]"), "마커 주석 착지");
            // ② 본체는 full-canvas 투명 호스트 계약 유지 — GlassPanelFill 미경유, "class GlassChrome" 신설 착지로 대체 판정
            Assert.That(src, Does.Contain("private static class GlassChrome"), "본체 fill 대체 핀 — class GlassChrome 신설 착지");
            Assert.That(src, Does.Contain("ChromeSub"), "신설 ChromeSub 글래스 칩(#1C232C@0.702) 착지");
            Assert.That(src, Does.Contain("ApplyGlassChrome()"), "ApplyGlassChrome 정의+호출(389) 착지");
            // ③ 글래스 라운드 — MakePanel 리터럴 r14.4(UTKTheme.GlassRadius 동일값, 144차 진실치 무수정)
            Assert.That(src, Does.Contain("panel.style.borderBottomLeftRadius = panel.style.borderBottomRightRadius = 14.4f;"),
                "글래스 r14.4 — MakePanel 리터럴 착지(GlassRadius 동일값)");
            // ④ 기능 핀 — ShopPanelBg(패널 글래스 fill 진실치) + MakePanel(패널 3종 공용) 잔존
            Assert.That(src, Does.Contain("private static readonly Color ShopPanelBg"), "기능 핀 — ShopPanelBg 잔존");
            Assert.That(src, Does.Contain("private VisualElement MakePanel(string name, Rect bounds)"), "기능 핀 — MakePanel 정의 잔존");
        }

        // ── T4 · Figma 15:4 — InventoryWindowUTK 본체 글래스 + 슬롯 지오메트리 무수정(244차 무훼손 증명) ──
        [Test]
        public void G1GlassChrome251_InventoryWindow_BodyGlassAndInvIconSizeIntact()
        {
            string src = System.IO.File.ReadAllText(InventorySourcePath);

            // ① [G1-15:4] 마커 착지
            Assert.That(src, Does.Contain("[G1-15:4]"), "마커 주석 착지");
            // ② 본체 fill — UTKTheme.GlassPanelFill 경유
            Assert.That(src, Does.Contain("UTKTheme.GlassPanelFill"), "본체 fill — UTKTheme.GlassPanelFill 경유");
            // ③ 본체 r14.4 4면 — UTKTheme.GlassRadius 참조
            Assert.That(src, Does.Contain("UTKTheme.GlassRadius"), "본체 r14.4 — UTKTheme.GlassRadius 참조");
            // ④ 기능 핀 — InvIconSize(슬롯 아이콘 지오메트리 진실원) 잔존 — [255차 P4-ICON] 사용자 지시 — 아이콘 꽉 참 계약으로 갱신(38.4→81.6)
            Assert.That(src, Does.Contain("public const float InvIconSize = 81.6f;"), "기능 핀 — InvIconSize 81.6f 잔존([255차 P4-ICON] 사용자 지시 — 아이콘 꽉 참 계약으로 갱신)");
        }

        // ── T5 · Figma 93:230 — QuestJournalUTK 본체 글래스 + 저널 폴링 무수정 ──
        [Test]
        public void G1GlassChrome251_QuestJournal_BodyGlassAndRefreshMsIntact()
        {
            string src = System.IO.File.ReadAllText(QuestSourcePath);

            // ① [G1-93:230] 마커 착지
            Assert.That(src, Does.Contain("[G1-93:230]"), "마커 주석 착지");
            // ② 본체 fill — UTKTheme.GlassPanelFill 경유
            Assert.That(src, Does.Contain("UTKTheme.GlassPanelFill"), "본체 fill — UTKTheme.GlassPanelFill 경유");
            // ③ 본체 r14.4 4면 — UTKTheme.GlassRadius 참조
            Assert.That(src, Does.Contain("UTKTheme.GlassRadius"), "본체 r14.4 — UTKTheme.GlassRadius 참조");
            // ④ 기능 핀 — RefreshMs(저널 실시간 폴링) 잔존(J키 도감 재배선 등 기능 로직 무수정)
            Assert.That(src, Does.Contain("private const long RefreshMs = 400L;"), "기능 핀 — RefreshMs 잔존(폴링 기능 무수정)");
        }

        // ── T6 · Figma 84:4 — GuardStatusWindowUTK 본체 글래스 + 장비 해제 상호작용 무수정(245차 무훼손 증명) ──
        [Test]
        public void G1GlassChrome251_GuardStatusWindow_BodyGlassAndTryUnequipGearIntact()
        {
            string src = System.IO.File.ReadAllText(GuardStatusSourcePath);

            // ① [G1-84:4] 마커 착지
            Assert.That(src, Does.Contain("[G1-84:4]"), "마커 주석 착지");
            // ② 본체 fill — UTKTheme.GlassPanelFill 경유
            Assert.That(src, Does.Contain("UTKTheme.GlassPanelFill"), "본체 fill — UTKTheme.GlassPanelFill 경유");
            // ③ 본체 r14.4 4면 — UTKTheme.GlassRadius 참조
            Assert.That(src, Does.Contain("UTKTheme.GlassRadius"), "본체 r14.4 — UTKTheme.GlassRadius 참조");
            // ④ 기능 핀 — TryUnequipGear(장비 클릭 해제 상호작용) 잔존 — 245차 무훼손 증명
            Assert.That(src, Does.Contain("TryUnequipGear(gearIndex)"), "기능 핀 — TryUnequipGear 잔존(245차 무훼손 증명)");
        }

        // ── T7 · Figma 70:4 — LootWindowUTK 본체 글래스(기존 GlassPanelFill 유지) + 등급 스트립 무수정 ──
        [Test]
        public void G1GlassChrome251_LootWindow_BodyGlassAndSetTierStripIntact()
        {
            string src = System.IO.File.ReadAllText(LootSourcePath);

            // ① [G1-70:4] 마커 착지
            Assert.That(src, Does.Contain("[G1-70:4]"), "마커 주석 착지");
            // ② 본체 fill — GlassChrome.Body + 기존 본체 모두 UTKTheme.GlassPanelFill 경유(본체는 기존 GlassPanelFill 유지)
            Assert.That(src, Does.Contain("UTKTheme.GlassPanelFill"), "본체 fill — UTKTheme.GlassPanelFill 경유");
            // ③ 본체 r14.4 4면 — UTKTheme.GlassRadius 참조
            Assert.That(src, Does.Contain("UTKTheme.GlassRadius"), "본체 r14.4 — UTKTheme.GlassRadius 참조");
            // ④ 기능 핀 — SetTierStrip(빈 셀 70:56 TierStrip 어휘 계약 호출) 잔존 + 70:56 진실치 주석 잔존
            Assert.That(src, Does.Contain("slot.SetTierStrip(true, UTKTheme.TextSub);"), "기능 핀 — SetTierStrip 어휘 계약 호출 잔존");
            Assert.That(src, Does.Contain("70:56"), "70:56 TierStrip 진실치 주석 잔존");
        }
    }
}
