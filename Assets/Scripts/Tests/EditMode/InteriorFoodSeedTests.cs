using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [실내 식재료·약초 시딩 핀] PlayerCastleInteriorPlaytest.GrantConstructionMaterials의
    /// 식재료/약초 지급 상수 계약 — 문자열 어서션 원칙(InteriorInventoryAndGoldTests 선례).
    /// 기존 건설 자재 5종·골드 시드의 핀은 InteriorInventoryAndGoldTests가 담당(본 테스트와 상호 무영향).
    /// 지급 아이템 정의는 PlayerInventory 단일 소스(표시명이 CookingWindowUTK의 RecipeCatalog
    /// 카테고리 해석 키) — 본 테스트는 지급 상수·경로만 고정한다.
    /// </summary>
    public sealed class InteriorFoodSeedTests
    {
        private const string PlaytestPath = "Assets/Scripts/Systems/PlayerCastleInteriorPlaytest.cs";

        [Test]
        public void InteriorPlaytest_FoodSeedConstants_Pinned()
        {
            // [식재료 지급 상수] 사과(Fruit)·당근·무(RootVeg)·옥수수(Grain)·호박(Veg)·붕어(Carp)·토끼고기(RegularMeat)
            // — 요리 실증 조합(사과+토끼고기·사과+붕어·당근+토끼고기)이 RecipeCatalog 카테고리 매칭으로 성립.
            string src = System.IO.File.ReadAllText(PlaytestPath);
            Assert.That(src, Does.Contain("GrantFoodAppleCount = 2")
                .And.Contain("GrantCropCarrotCount = 2")
                .And.Contain("GrantCropCornCount = 2")
                .And.Contain("GrantCropPumpkinCount = 1")
                .And.Contain("GrantCropRadishCount = 1")
                .And.Contain("GrantFishCommonCount = 2")
                .And.Contain("GrantRabbitMeatCount = 2"),
                "식재료 지급 상수 — 과일 1·작물 4·생선 1·몬스터 고기 1.");
            Assert.That(src, Does.Contain("inv.AddItem(PlayerInventory.Fruit_Apple, GrantFoodAppleCount)")
                .And.Contain("inv.AddItem(PlayerInventory.Crop_Carrot, GrantCropCarrotCount)")
                .And.Contain("inv.AddItem(PlayerInventory.Crop_Corn, GrantCropCornCount)")
                .And.Contain("inv.AddItem(PlayerInventory.Crop_Pumpkin, GrantCropPumpkinCount)")
                .And.Contain("inv.AddItem(PlayerInventory.Crop_Radish, GrantCropRadishCount)")
                .And.Contain("inv.AddItem(PlayerInventory.Fish_Common, GrantFishCommonCount)"),
                "식재료 지급은 PlayerInventory 상수 경유 — 리터럴 산개 금지.");
            Assert.That(src, Does.Contain("RecipeCatalog.MonsterMeatItem(\"보통 육류\", \"토끼고기\")"),
                "토끼고기 지급은 RecipeCatalog 몬스터 재료 팩토리 경유(주방 저장고 시딩과 동일 단일 소스).");
        }

        [Test]
        public void InteriorPlaytest_HerbSeedConstants_Pinned_NotForCooking()
        {
            // [약초 지급 상수] 약초=약물 크래프트 용, 요리 제외 — 소비처는 연금술대(P4 배선).
            string src = System.IO.File.ReadAllText(PlaytestPath);
            Assert.That(src, Does.Contain("GrantHerbRedCount = 5")
                .And.Contain("GrantHerbYakchoCount = 10"),
                "약초 지급 상수 — 치유초·약초(공용).");
            Assert.That(src, Does.Contain("inv.AddItem(PlayerInventory.Herb_Red, GrantHerbRedCount)")
                .And.Contain("inv.AddItem(PlayerInventory.Herb_Yakcho, GrantHerbYakchoCount)"),
                "약초 지급은 PlayerInventory 상수 경유 — 리터럴 산개 금지.");
            Assert.That(src, Does.Contain("약초=약물 크래프트 용, 요리 제외"),
                "약초 용도 명시 — 요리는 RecipeCatalog 2~3재료 카테고리 조합이라 약초 미소비(구조상 제외).");
        }

        [Test]
        public void InteriorPlaytest_FoodSeed_SharesOneShotGuard()
        {
            // 식재료·약초 지급은 기존 1회성 가드(_constructionMaterialsGranted) 안에서 이뤄진다 —
            // 셋업 재호출 시 건설 자재와 함께 중복 지급 차단 계약 유지.
            string src = System.IO.File.ReadAllText(PlaytestPath);
            Assert.That(src, Does.Contain("if (_constructionMaterialsGranted) return;"),
                "1회성 가드 선두 조기 반환 — 식재료·약초 포함 전 지급 계약.");
            int addIdx = src.IndexOf("inv.AddItem(PlayerInventory.Fruit_Apple", System.StringComparison.Ordinal);
            int guardIdx = src.IndexOf("if (_constructionMaterialsGranted) return;", System.StringComparison.Ordinal);
            int flagSetIdx = src.IndexOf("_constructionMaterialsGranted = true;", System.StringComparison.Ordinal);
            Assert.That(addIdx, Is.GreaterThan(guardIdx).And.LessThan(flagSetIdx),
                "식재료 지급은 가드 판정 이후·플래그 설정 이전 구간에 위치 — 가드 계약 내부.");
        }
    }
}
