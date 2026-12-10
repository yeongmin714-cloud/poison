using NUnit.Framework;
using ProjectName.UI.Toolkit;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [272차 Phase A3] 보스 HUD BossHudUTK — 원장 371:58(480×78 r10) 전수 진실치 회귀.
    /// 원장: docs/272_ROUND_SPEC.md §Phase A3(판독 2026-12-08).
    /// 창/칩/체력바 토큰은 소스계약 핀(File.ReadAllText — EventVideoPanel271Tests 선례)으로 고정하고,
    /// 행동 검증은 EditMode 안전 영역인 순수 판정/스케일/포맷 정적 함수(IsBossOrLordTag/ShouldShow/
    /// FillWidthForRatio/FormatLevelText)에 집중한다(UI Toolkit 개방은 런타임 UIRoot 의존 — 개방하지 않는다).
    /// </summary>
    public class BossHud272Tests
    {
        private const string HudSource = "Assets/Scripts/UI/Toolkit/BossHudUTK.cs";

        // ── (a) 소스계약 핀 — 창 토큰(480×78 r10 / top 36 / #161B22@0.92 float-form) ──
        [Test]
        public void WindowTokens_SourcePin()
        {
            string src = System.IO.File.ReadAllText(HudSource);
            Assert.That(src, Does.Contain("WinW = 480f"), "창 폭 480(371:58)");
            Assert.That(src, Does.Contain("WinH = 78f"), "창 높이 78(371:58)");
            Assert.That(src, Does.Contain("WinRadius = 10f"), "창 r10(371:58)");
            Assert.That(src, Does.Contain("TopY = 36f"), "상단 중앙 top 36(371:58)");
            Assert.That(src, Does.Contain("0x16 / 255f, 0x1B / 255f, 0x22 / 255f"), "창 fill #161B22 float-form(371:58)");
            Assert.That(src, Does.Contain("0.92f"), "창 fill 알파 0.92(371:58)");
            Assert.That(src, Does.Contain("UTKWindowChrome.Frameless"), "Frameless 크롬 — 닫기 버튼/ESC 미설치(자동 제어만)");
        }

        // ── (b) 소스계약 핀 — BOSS칩·Lv칩 토큰(42×24 / 'BOSS' / 43×22) ──
        [Test]
        public void ChipTokens_SourcePin()
        {
            string src = System.IO.File.ReadAllText(HudSource);
            Assert.That(src, Does.Contain("ChipW = 42f"), "BOSS칩 폭 42(371:58)");
            Assert.That(src, Does.Contain("ChipH = 24f"), "BOSS칩 높이 24(371:58)");
            Assert.That(src, Does.Contain("\"BOSS\""), "BOSS칩 라벨 'BOSS'(371:58)");
            Assert.That(src, Does.Contain("LvChipW = 43f"), "Lv칩 폭 43(371:58)");
            Assert.That(src, Does.Contain("LvChipH = 22f"), "Lv칩 높이 22(371:58)");
        }

        // ── (c) 소스계약 핀 — 체력바·광택 토큰(450×16 r8 트랙 / 필 r6 / 광택 326.5×1.0) ──
        [Test]
        public void BarTokens_SourcePin()
        {
            string src = System.IO.File.ReadAllText(HudSource);
            Assert.That(src, Does.Contain("BarW = 450f"), "체력바 폭 450(371:58)");
            Assert.That(src, Does.Contain("BarH = 16f"), "체력바 높이 16(371:58)");
            Assert.That(src, Does.Contain("BarTrackRadius = 8f"), "트랙 r8(371:58)");
            Assert.That(src, Does.Contain("BarFillRadius = 6f"), "필 r6(371:58)");
            Assert.That(src, Does.Contain("GlossW = 326.5f"), "하단 광택 폭 326.5(371:58 — 필 상단 하이라이트)");
        }

        // ── (d) 소스계약 핀 — 골격 계약(persistent CoGroup / 클릭 통과 / UTKWindowBase) ──
        [Test]
        public void SkeletonContract_SourcePin()
        {
            string src = System.IO.File.ReadAllText(HudSource);
            Assert.That(src, Does.Contain("CoGroup => \"persistent\""), "persistent CoGroup(FishingUTK 선례 — 시스템 상태 연동 자동 개폐 HUD)");
            Assert.That(src, Does.Contain("pickingMode = PickingMode.Ignore"), "게임 월드 클릭 통과 — 조작 경로 없음");
            Assert.That(src, Does.Contain("UTKWindowBase"), "UTKWindowBase 상속(DynamicEventUTK/EventVideoPanelUTK 골격 선례)");
        }

        // ── (e) 소스계약 핀 — 순수 함수 시그니처 + 원장 스케일 공식 ──
        [Test]
        public void PureHelperSignatures_SourcePin()
        {
            string src = System.IO.File.ReadAllText(HudSource);
            Assert.That(src, Does.Contain("public static bool IsBossOrLordTag(string tag)"), "순수 태그 판정 함수");
            Assert.That(src, Does.Contain("tag == \"Boss\" || tag == \"Lord\""), "Boss/Lord 태그 리터럴(StealthAssassination.cs:215 CompareTag 선례의 문자열 등가)");
            Assert.That(src, Does.Contain("public static bool ShouldShow(bool engagedTargetAlive, string targetTag)"), "순수 표출 조건 함수(생존 && 태그)");
            Assert.That(src, Does.Contain("public static float FillWidthForRatio(float ratio)"), "순수 필 폭 스케일 함수");
            Assert.That(src, Does.Contain("r * (BarW - 4f)"), "필 폭 = 비율×내폭 446(450−2×2 필 인셋) — 원장 스케일 75% → 334.5");
            Assert.That(src, Does.Contain("public static string FormatLevelText(int level)"), "순수 레벨 포맷 함수");
            Assert.That(src, Does.Contain("\"Lv.\" + level"), "'Lv.' + 레벨 결합(A1 배지와 동일 이원화 형식)");
        }

        // ── (f) 행동 — 순수 태그 판정(Boss/Lord만 참) ──
        [Test]
        public void IsBossOrLordTag_MatchesBossAndLordOnly()
        {
            Assert.That(BossHudUTK.IsBossOrLordTag("Boss"), Is.True, "'Boss' 태그 → 표출 대상");
            Assert.That(BossHudUTK.IsBossOrLordTag("Lord"), Is.True, "'Lord' 태그 → 표출 대상(영주)");
            Assert.That(BossHudUTK.IsBossOrLordTag("Enemy"), Is.False, "기타 태그 → 비대상");
            Assert.That(BossHudUTK.IsBossOrLordTag("boss"), Is.False, "대소문자 구분(문자열 등가 계약)");
            Assert.That(BossHudUTK.IsBossOrLordTag(null), Is.False, "null 태그 → 비대상(NRE 없음)");
        }

        // ── (g) 행동 — 표출 조건(교전 대상 생존 && 태그 Boss/Lord — Show/Hide 조건 행동) ──
        [Test]
        public void ShouldShow_GatesAliveTargetAndTag()
        {
            Assert.That(BossHudUTK.ShouldShow(true, "Boss"), Is.True, "생존 교전 대상 + Boss 태그 → Show");
            Assert.That(BossHudUTK.ShouldShow(true, "Lord"), Is.True, "생존 교전 대상 + Lord 태그 → Show");
            Assert.That(BossHudUTK.ShouldShow(false, "Boss"), Is.False, "대상 사망(전투 상태 아님) → 즉시 숨김");
            Assert.That(BossHudUTK.ShouldShow(false, "Lord"), Is.False, "영주 사망 → 즉시 숨김");
            Assert.That(BossHudUTK.ShouldShow(true, "Animal"), Is.False, "Boss/Lord 외 태그 → 숨김");
            Assert.That(BossHudUTK.ShouldShow(false, null), Is.False, "생존 무관 태그 부재 → 숨김");
        }

        // ── (h) 행동 — 필 폭 스케일(트랙-필 원장 스케일 계약: 75% → 334.5, 내폭 446 기준) ──
        [Test]
        public void FillWidthForRatio_ScalesInnerTrackWidth()
        {
            Assert.That(BossHudUTK.FillWidthForRatio(0.75f), Is.EqualTo(334.5f).Within(1e-3), "75% → 334.5(원장 실측 스케일 — 내폭 446 기준)");
            Assert.That(BossHudUTK.FillWidthForRatio(0f), Is.EqualTo(0f), "0% → 0(잔상 방지 폭)");
            Assert.That(BossHudUTK.FillWidthForRatio(1f), Is.EqualTo(446f).Within(1e-3), "100% → 446(내폭 전체 = 450−2×2)");
            Assert.That(BossHudUTK.FillWidthForRatio(-0.5f), Is.EqualTo(0f), "음수 클램프 → 0");
            Assert.That(BossHudUTK.FillWidthForRatio(1.5f), Is.EqualTo(446f).Within(1e-3), "1 초과 클램프 → 내폭 전체");
        }

        // ── (i) 행동 — 레벨 포맷('Lv.N') ──
        [Test]
        public void FormatLevelText_ProducesLvPrefix()
        {
            Assert.That(BossHudUTK.FormatLevelText(30), Is.EqualTo("Lv.30"), "'Lv.' + 레벨 결합(원장 Lv칩 표기)");
            Assert.That(BossHudUTK.FormatLevelText(1), Is.EqualTo("Lv.1"), "1자리 레벨");
            Assert.That(BossHudUTK.FormatLevelText(0), Is.EqualTo("Lv.0"), "0 레벨 가드");
        }
    }
}
