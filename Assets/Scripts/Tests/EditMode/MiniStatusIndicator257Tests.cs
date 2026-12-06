using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [257차 P-B] 체력바 위 미니 상태이상 인디케이터 계약테스트 (docs/257_ROUND_SPEC.md Task B).
    ///  · EditMode 규약: 런타임 인스턴스화 없이 순수 정적 판정 + File.ReadAllText 문자열 소스핀만 수행
    ///    (AcquisitionCinemaTests 선례). IMGUI OnGUI는 EditMode 실행 불가 → 배선/상수/어휘 참조를 소스핀으로 고정.
    ///  · 형제 소유 파일(CombatantStatusEffectSystem.cs/StatusEffectVocabulary.cs)은 파일 존재 기준 핀만 —
    ///    내용 단정은 하지 않는다(형제 병렬 진행 중 변경 충돌 방지).
    ///  · 금지 파일 미편집 핀: StatusEffectBarUTK(플레이어 바 유지 — 신규 미니 없음)/PlayerStatusEffectSystem.
    /// </summary>
    [TestFixture]
    public class MiniStatusIndicator257Tests
    {
        private const string GuardHeadPath = "Assets/Scripts/Systems/GuardHeadUI.cs";
        private const string MonsterHeadPath = "Assets/Scripts/Systems/MonsterHeadUI.cs";
        private const string PlayerBarPath = "Assets/Scripts/UI/Toolkit/StatusEffectBarUTK.cs";
        private const string PlayerSystemPath = "Assets/Scripts/Systems/PlayerStatusEffectSystem.cs";
        private const string CombatantSystemPath = "Assets/Scripts/Systems/CombatantStatusEffectSystem.cs";
        private const string VocabularyPath = "Assets/Scripts/Systems/StatusEffectVocabulary.cs";

        private static string GuardSrc => File.ReadAllText(GuardHeadPath);
        private static string MonsterSrc => File.ReadAllText(MonsterHeadPath);

        // ── 1. 미니 행 OnGUI 배선 소스핀 (두 head UI 공통) ──

        [Test]
        public void MiniRow_WiredInGuardHeadUI_OnGUI()
        {
            string src = GuardSrc;
            StringAssert.Contains("[257차 P-B]", src, "마커");
            StringAssert.Contains("GetActiveEffects()", src, "CombatantStatusEffectSystem 폴링 배선");
            StringAssert.Contains("DrawMiniStatusRow(", src, "미니 행 드로우 호출");
            StringAssert.Contains("bool miniActive", src, "활성 게이트 변수");
            StringAssert.Contains("GetComponent<CombatantStatusEffectSystem>()", src, "데이터 소스 GetComponent(병사)");
        }

        [Test]
        public void MiniRow_WiredInMonsterHeadUI_OnGUI()
        {
            string src = MonsterSrc;
            StringAssert.Contains("[257차 P-B]", src, "마커");
            StringAssert.Contains("GetActiveEffects()", src, "CombatantStatusEffectSystem 폴링 배선");
            StringAssert.Contains("DrawMiniStatusRow(", src, "미니 행 드로우 호출");
            StringAssert.Contains("bool miniActive", src, "활성 게이트 변수");
            StringAssert.Contains("GetComponent<CombatantStatusEffectSystem>()", src, "데이터 소스 GetComponent(몬스터)");
        }

        // ── 2. 축소 상수 소스핀 — IconSize 44의 1/3(14.67→15), 간격 6의 1/3 근사(2) ──

        [Test]
        public void MiniRow_ReducedConstants_Pinned15And2_BothHeadUIs()
        {
            foreach (var src in new[] { GuardSrc, MonsterSrc })
            {
                StringAssert.Contains("internal const float MiniIconSize = 15f;", src,
                    "축소 크기 15px — StatusEffectVocabulary.IconSize(44)의 1/3 = 14.67 반올림");
                StringAssert.Contains("internal const float MiniGap = 2f;", src,
                    "축소 간격 2px — 원장 IconGap 6의 1/3 근사");
                StringAssert.Contains("StatusEffectVocabulary.IconSize", src, "축소 근거 주석이 어휘 원장을 인용");
                StringAssert.Contains("StatusEffectVocabulary.IconGap", src, "간격 근거 주석이 어휘 원장을 인용");
            }
        }

        // ── 3. 동일 어휘 소스핀 — 색은 StatusEffectVocabulary.EffectColor 정적 참조(단일 소스) ──

        [Test]
        public void MiniRow_UsesSharedVocabularyColor_BothHeadUIs()
        {
            foreach (var src in new[] { GuardSrc, MonsterSrc })
            {
                StringAssert.Contains("StatusEffectVocabulary.EffectColor(", src,
                    "미니 행 색 = 플레이어 바와 동일 어휘 정적 참조");
                Assert.False(src.Contains("StatusEffectBarUTK"), "head UI는 플레이어 바 원장을 직접 참조하지 않음(어휘 단일 소스 경유)");
            }
        }

        // ── 4. 비활성 미표기 소스핀 — 0건/미부착(null) 모두 그리지 않음 ──

        [Test]
        public void MiniRow_NoDrawWhenInactiveOrSystemMissing()
        {
            foreach (var src in new[] { GuardSrc, MonsterSrc })
            {
                StringAssert.Contains("_fx != null ? _fx.GetActiveEffects() : null", src,
                    "시스템 미부착(null) → miniEffects null → 미표기(호환)");
                StringAssert.Contains("miniEffects != null && miniEffects.Count > 0", src,
                    "활성 이펙트 0건 → 미표기");
            }
        }

        // ── 5. 첫 표시 1회 로그 핀 — 해시 캐시로 상태 변화 재로그 금지 ──

        [Test]
        public void MiniRow_FirstDisplayLogOnce_WithCache()
        {
            foreach (var src in new[] { GuardSrc, MonsterSrc })
            {
                StringAssert.Contains("[257차][MiniStatus]", src, "로그 접두 규약");
                StringAssert.Contains("if (_miniLogged) return;", src, "해시 캐시 — 재로그 금지");
                StringAssert.Contains("_miniLogged = true;", src, "캐시 갱신");
            }
        }

        // ── 6. 형제(Task A) 파일 존재 핀 — 내용 단정 없음(파일 존재 기준 계약) ──

        [Test]
        public void SiblingSystems_FilesExist()
        {
            Assert.True(File.Exists(CombatantSystemPath), "CombatantStatusEffectSystem.cs 존재(형제 소유 — 폴링 대상)");
            Assert.True(File.Exists(VocabularyPath), "StatusEffectVocabulary.cs 존재(형제 소유 — 어휘 단일 소스)");
        }

        // ── 7. 플레이어 경로 무손상 핀 — 기존 StatusEffectBarUTK 유지, 신규 미니 없음 ──

        [Test]
        public void PlayerBar_NoMiniIndicatorAdded()
        {
            if (!File.Exists(PlayerBarPath))
            {
                Assert.Ignore("StatusEffectBarUTK.cs 미존재 — 구성 변경 시 재검토");
                return;
            }
            string src = File.ReadAllText(PlayerBarPath);
            Assert.False(src.Contains("MiniStatus"), "플레이어 바에 신규 미니 없음(사용자 지시 — 기존 UI 유지)");
            Assert.False(src.Contains("MiniIconSize"), "플레이어 바는 축소 상수를 도입하지 않음(원장 44 유지)");
        }

        [Test]
        public void PlayerSystem_UntouchedByTaskB()
        {
            string src = File.ReadAllText(PlayerSystemPath);
            Assert.False(src.Contains("MiniStatus"), "PlayerStatusEffectSystem은 Task B 편집 대상 아님(금지 목록)");
        }

        // ── 8. 기존 head UI 테스트 grep 충돌 확인 — 본 테스트 외 HeadUI 참조 테스트 부재 ──

        [Test]
        public void NoGrepConflict_WithExistingHeadUITests()
        {
            string self = Path.GetFileName(typeof(MiniStatusIndicator257Tests).Name + ".cs");
            string dir = "Assets/Scripts/Tests/EditMode";
            if (!Directory.Exists(dir))
            {
                Assert.Ignore("Tests/EditMode 디렉터리 미존재 — 구성 변경 시 재검토");
                return;
            }
            foreach (string file in Directory.GetFiles(dir, "*.cs"))
            {
                if (Path.GetFileName(file) == self) continue;
                string src = File.ReadAllText(file);
                Assert.False(src.Contains("GuardHeadUI") || src.Contains("MonsterHeadUI"),
                    $"기존 테스트와 head UI 참조 충돌 없음 확인: {file}");
            }
        }
    }
}
