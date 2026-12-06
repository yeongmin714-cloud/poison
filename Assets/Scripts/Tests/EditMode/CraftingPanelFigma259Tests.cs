// [259차] 계약테스트 — 물약(64:337)·장비(63:5) crafting-panel 진실치 핀 + 배선 5곳 + 폐기 주석.
// 소스스캔 방식 — CookingWindowFigmaPhase4Tests 선례(File.ReadAllText 기반 Contains/Does.Not.Contain).
// 진실원: docs/259_CRAFT_PANEL_SPEC.md + docs/figma_truth_259/(digest_64_337·digest_63_5).
// 임의 발명 금지 — 핀 문자열은 구현 파일의 문자열 그대로.
using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    public class CraftingPanelFigma259Tests
    {
        private const string AlchemyPanelPath = "Assets/Scripts/UI/Toolkit/AlchemyCraftingPanelUTK.cs";
        private const string WeaponPanelPath = "Assets/Scripts/UI/Toolkit/WeaponCraftingPanelUTK.cs";
        private const string ConstructionWindowPath = "Assets/Scripts/UI/Toolkit/ConstructionWindowUTK.cs";
        private const string AlchemyStationPath = "Assets/Scripts/UI/AlchemyStation.cs";
        private const string CraftingStationPath = "Assets/Scripts/UI/CraftingStation.cs";
        private const string TerritoryCraftingStationPath = "Assets/Scripts/UI/TerritoryCraftingStation.cs";
        private const string OldAlchemyBenchPath = "Assets/Scripts/UI/Toolkit/AlchemyBenchUTK.cs";
        private const string OldWeaponForgePath = "Assets/Scripts/UI/Toolkit/WeaponForgeUTK.cs";
        private const string OldCraftingWindowPath = "Assets/Scripts/UI/Toolkit/CraftingWindowUTK.cs";

        private static string Read(string path) => System.IO.File.ReadAllText(path);

        // ── 핀 1. 양 패널 글래스 크롬 계약: #161B22@0.702 · r14.4 (UTKTheme.ApplyFigmaGlass) ──
        [Test]
        public void GlassChrome_BothPanels_Figma259()
        {
            string alchemy = Read(AlchemyPanelPath);
            string weapon = Read(WeaponPanelPath);
            Assert.That(alchemy, Does.Contain("UTKTheme.ApplyFigmaGlass(panel)"),
                "물약 패널 글래스 — UTKTheme.ApplyFigmaGlass 적용.");
            Assert.That(alchemy, Does.Contain("#161B22@0.702"),
                "물약 패널 글래스 채움 — #161B22@0.702 (Figma 64:337).");
            Assert.That(alchemy, Does.Contain("r14.4"),
                "물약 패널 글래스 반경 — r14.4 (글래스 크롬 계약).");
            Assert.That(weapon, Does.Contain("UTKTheme.ApplyFigmaGlass(panel)"),
                "장비 패널 글래스 — UTKTheme.ApplyFigmaGlass 적용.");
            Assert.That(weapon, Does.Contain("#161B22@0.702"),
                "장비 패널 글래스 채움 — #161B22@0.702.");
            Assert.That(weapon, Does.Contain("r14.4"),
                "장비 패널 글래스 반경 — r14.4 (글래스 크롬 계약).");
        }

        // ── 핀 2. 물약 6탭: 전체·공격성·회복성·마약성·정신성·물리성 (폭 70/72.4, fs14.4, 컨테이너 h36.2) ──
        [Test]
        public void AlchemyTabs_SixTabs_Figma259()
        {
            string src = Read(AlchemyPanelPath);
            Assert.That(src, Does.Contain("AddTab(_tabsHost, \"전체\""), "물약 탭 1 — 전체.");
            Assert.That(src, Does.Contain("AddTab(_tabsHost, \"공격성\""), "물약 탭 2 — 공격성.");
            Assert.That(src, Does.Contain("AddTab(_tabsHost, \"회복성\""), "물약 탭 3 — 회복성.");
            Assert.That(src, Does.Contain("AddTab(_tabsHost, \"마약성\""), "물약 탭 4 — 마약성.");
            Assert.That(src, Does.Contain("AddTab(_tabsHost, \"정신성\""), "물약 탭 5 — 정신성.");
            Assert.That(src, Does.Contain("AddTab(_tabsHost, \"물리성\""), "물약 탭 6 — 물리성.");
            Assert.That(src, Does.Contain("private const float TabActiveWidth = 70f;"),
                "물약 탭 활성 폭 70 — digest 64:23-33.");
            Assert.That(src, Does.Contain("private const float TabInactiveWidth = 72.4f;"),
                "물약 탭 비활성 폭 72.4 — digest 64:23-33.");
            Assert.That(src, Does.Contain("private const float TabLabelFontSize = 14.4f;"),
                "물약 탭 라벨 fs14.4 — digest 64:23-33.");
            Assert.That(src, Does.Contain("private const float TabHeight = 36.2f;"),
                "물약 탭 컨테이너 h36.2 — digest 64:23-33.");
        }

        // ── 핀 3. 장비 4탭: 전체·무기·장비·도구 (폭 108.6/111, fs15.6, h37.2) ──
        [Test]
        public void WeaponTabs_FourTabs_Figma259()
        {
            string src = Read(WeaponPanelPath);
            Assert.That(src, Does.Contain("AddTab(_tabsHost, \"전체\""), "장비 탭 1 — 전체.");
            Assert.That(src, Does.Contain("AddTab(_tabsHost, \"무기\""), "장비 탭 2 — 무기.");
            Assert.That(src, Does.Contain("AddTab(_tabsHost, \"장비\""), "장비 탭 3 — 장비.");
            Assert.That(src, Does.Contain("AddTab(_tabsHost, \"도구\""), "장비 탭 4 — 도구.");
            Assert.That(src, Does.Contain("private const float TabActiveWidth = 108.6f;"),
                "장비 탭 활성 폭 108.6 — digest 63:29-38.");
            Assert.That(src, Does.Contain("private const float TabInactiveWidth = 111f;"),
                "장비 탭 비활성 폭 111 — digest 63:29-38.");
            Assert.That(src, Does.Contain("private const float TabLabelFontSize = 15.6f;"),
                "장비 탭 라벨 fs15.6 — digest 63:29-38.");
            Assert.That(src, Does.Contain("private const float TabHeight = 37.2f;"),
                "장비 탭 컨테이너 h37.2 — digest 63:29-38.");
        }

        // ── 핀 4. 조합 라벨: '연금 레시피 슬롯'(물약) / '조합 레시피 슬롯'(장비) ──
        [Test]
        public void CombinationSectionLabels_Figma259()
        {
            Assert.That(Read(AlchemyPanelPath), Does.Contain("연금 레시피 슬롯"),
                "물약 조합 라벨 — '연금 레시피 슬롯' (digest 64:35).");
            Assert.That(Read(WeaponPanelPath), Does.Contain("조합 레시피 슬롯"),
                "장비 조합 라벨 — '조합 레시피 슬롯' (digest 63:35).");
        }

        // ── 핀 5. 성공률 라벨: '제조 성공 확률'(물약) / '제작 성공 확률'(장비) ──
        [Test]
        public void SuccessRateLabels_Figma259()
        {
            Assert.That(Read(AlchemyPanelPath), Does.Contain("제조 성공 확률"),
                "물약 성공률 라벨 — '제조 성공 확률' (digest 64:61).");
            Assert.That(Read(WeaponPanelPath), Does.Contain("제작 성공 확률"),
                "장비 성공률 라벨 — '제작 성공 확률' (digest 63:61).");
        }

        // ── 핀 6. 푸터 버튼: '물약 제조하기 (BREW)' / '아이템 제작하기 (CRAFT)' ──
        [Test]
        public void FooterButtonLabels_Figma259()
        {
            Assert.That(Read(AlchemyPanelPath), Does.Contain("물약 제조하기 (BREW)"),
                "물약 푸터 버튼 — '물약 제조하기 (BREW)' (digest 64:99).");
            Assert.That(Read(WeaponPanelPath), Does.Contain("아이템 제작하기 (CRAFT)"),
                "장비 푸터 버튼 — '아이템 제작하기 (CRAFT)' (digest 63:99).");
        }

        // ── 핀 7. 디테일 헤딩: '물약 성분 및 제조 정보' / '무기 사양 및 제작 정보' ──
        [Test]
        public void DetailHeadings_Figma259()
        {
            Assert.That(Read(AlchemyPanelPath), Does.Contain("물약 성분 및 제조 정보"),
                "물약 디테일 헤딩 — '물약 성분 및 제조 정보' (digest 64:153).");
            Assert.That(Read(WeaponPanelPath), Does.Contain("무기 사양 및 제작 정보"),
                "장비 디테일 헤딩 — '무기 사양 및 제작 정보' (digest 63:153).");
        }

        // ── 핀 8. 배선 5곳 — 신규 Open 존재 + 구 Open 부재(UTK 우선 분기) ──
        [Test]
        public void Wiring_FiveSites_NewOpenPresent_OldOpenAbsent_Figma259()
        {
            string construction = Read(ConstructionWindowPath);
            // ①~② ConstructionWindowUTK.OnFacilityOpenRequested 2케이스
            Assert.That(construction, Does.Contain("case \"forge\": WeaponCraftingPanelUTK.Open(); break;"),
                "배선① forge → WeaponCraftingPanelUTK.Open ([259차 §4]).");
            Assert.That(construction, Does.Contain("case \"alchemy_facility\": AlchemyCraftingPanelUTK.Open(); break;"),
                "배선② alchemy_facility → AlchemyCraftingPanelUTK.Open ([259차 §4]).");
            Assert.That(construction, Does.Not.Contain("CraftingWindowUTK.Open();"),
                "배선① — 구 CraftingWindowUTK.Open 잔존 0.");
            Assert.That(construction, Does.Not.Contain("AlchemyBenchUTK.Open();"),
                "배선② — 구 AlchemyBenchUTK.Open 잔존 0.");
            // ③ AlchemyStation
            string alchemyStation = Read(AlchemyStationPath);
            Assert.That(alchemyStation, Does.Contain("ProjectName.UI.Toolkit.AlchemyCraftingPanelUTK.Open();"),
                "배선③ AlchemyStation → AlchemyCraftingPanelUTK.Open ([259차 §4]).");
            Assert.That(alchemyStation, Does.Not.Contain("AlchemyBenchUTK.Open();"),
                "배선③ — 구 AlchemyBenchUTK.Open 잔존 0.");
            // ④ CraftingStation
            string craftingStation = Read(CraftingStationPath);
            Assert.That(craftingStation, Does.Contain("ProjectName.UI.Toolkit.WeaponCraftingPanelUTK.Open();"),
                "배선④ CraftingStation → WeaponCraftingPanelUTK.Open ([259차 §4]).");
            Assert.That(craftingStation, Does.Not.Contain("WeaponForgeUTK.Open();"),
                "배선④ — 구 WeaponForgeUTK.Open 잔존 0.");
            // ⑤ TerritoryCraftingStation
            string territory = Read(TerritoryCraftingStationPath);
            Assert.That(territory, Does.Contain("ProjectName.UI.Toolkit.WeaponCraftingPanelUTK.Open();"),
                "배선⑤ TerritoryCraftingStation → WeaponCraftingPanelUTK.Open ([259차 §4]).");
            Assert.That(territory, Does.Not.Contain("WeaponForgeUTK.Open();"),
                "배선⑤ — 구 WeaponForgeUTK.Open 잔존 0.");
        }

        // ── 핀 9. 폐기 주석 3파일 — '[259차] 폐기' 헤더 존재 ──
        [Test]
        public void DeprecationHeaders_ThreeFiles_Figma259()
        {
            Assert.That(Read(OldAlchemyBenchPath), Does.Contain("[259차] 폐기"),
                "폐기 주석 — AlchemyBenchUTK (승계 AlchemyCraftingPanelUTK).");
            Assert.That(Read(OldWeaponForgePath), Does.Contain("[259차] 폐기"),
                "폐기 주석 — WeaponForgeUTK (승계 WeaponCraftingPanelUTK).");
            Assert.That(Read(OldCraftingWindowPath), Does.Contain("[259차] 폐기"),
                "폐기 주석 — CraftingWindowUTK (승계 WeaponCraftingPanelUTK).");
        }

        // ── 핀 10. 탭 필터 키워드 부록 문자열 — 구현 파일의 문자열 그대로(임의 발명 금지) ──
        [Test]
        public void TabFilterKeywordAppendedStrings_Figma259()
        {
            string alchemy = Read(AlchemyPanelPath);
            Assert.That(alchemy, Does.Contain("{ \"attack\", \"power\", \"괴력\", \"화염\", \"독\", \"burn\" }"),
                "부록 — 물약 공격성 키워드 6셋.");
            Assert.That(alchemy, Does.Contain("{ \"hp\", \"mp\", \"heal\", \"회복\", \"치유\" }"),
                "부록 — 물약 회복성 키워드 5셋.");
            Assert.That(alchemy, Does.Contain("{ \"sedative\", \"마약\" }"),
                "부록 — 물약 마약성 키워드 2셋.");
            Assert.That(alchemy, Does.Contain("{ \"stealth\", \"은신\", \"정신\", \"환각\" }"),
                "부록 — 물약 정신성 키워드 4셋.");
            Assert.That(alchemy, Does.Contain("{ \"defense\", \"agility\", \"방어\", \"민첩\", \"강철\" }"),
                "부록 — 물약 물리성 키워드 5셋.");
            string weapon = Read(WeaponPanelPath);
            Assert.That(weapon, Does.Contain("{ \"weapon\", \"sword\", \"bow\", \"검\", \"활\", \"도끼\", \"망치\" }"),
                "부록 — 장비 무기 키워드 7셋.");
            Assert.That(weapon, Does.Contain("{ \"armor\", \"helm\", \"shield\", \"갑옷\", \"투구\", \"방패\" }"),
                "부록 — 장비 장비 키워드 6셋.");
            Assert.That(weapon, Does.Contain("{ \"tool\", \"pickaxe\", \"곡괭이\", \"도구\" }"),
                "부록 — 장비 도구 키워드 4셋.");
        }
    }
}
