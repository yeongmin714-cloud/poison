using System.Linq;
using System.Reflection;
using NUnit.Framework;
using ProjectName.Core;
using ProjectName.UI.Toolkit;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [P6] 조합 80종 경로의 약초 id 번역 핀.
    /// (1) 조합 레시피 MatIds가 실제 인벤 약초 아이템(GetItemById≠null·Herb)으로 노출 —
    ///     베이스 배치/매칭(GetItemCount)·CraftAlchemy 소비(RemoveItem) 체인이 인벤 아이템에서 끝난다.
    ///     대표 실측: H1(회복꽃)+H2(생명수뿌리) → 만능 치유액 = herb_red×2(1:1 매핑 + 회복성 폴백).
    /// (2) 매핑 테이블은 Core의 단일 진실 공급원으로 이전 — UI 파일에 구 테이블 잔존 0건.
    /// EditMode 규약: AddComponent Awake 미실행 → 레시피는 리플렉션 경유(DrugHerbMappingTests 선례).
    /// </summary>
    public class PotionComboMappingTests
    {
        // ── 핀 1: 조합 재료 = 실제 인벤 약초 아이템(행위 증명) ──
        [Test]
        public void ComboRecipes_IngredientsTranslateToRealInventoryHerbItems()
        {
            var recipes = GetBenchRecipes();
            var comboRecipes = recipes.Where(r => !r.ResultId.StartsWith("drug_")).ToList();
            Assert.That(comboRecipes.Count, Is.GreaterThanOrEqualTo(75),
                "조합 80종이 노출된다(마약 단계 제외).");
            foreach (var recipe in comboRecipes)
            {
                Assert.That(recipe.MatIds, Is.Not.Null, "조합 레시피 재료: " + recipe.ResultId);
                foreach (string herbId in recipe.MatIds)
                {
                    var item = PlayerInventory.GetItemById(herbId);
                    Assert.That(item, Is.Not.Null, "조합 재료는 실제 인벤 약초여야 한다: " + herbId);
                    Assert.That(item.category, Is.EqualTo(PlayerInventory.ItemCategory.Herb), herbId);
                }
            }
        }

        // ── 핀 1-대표: 만능 치유액(H1+H2) = herb_red×2 인벤 약초 조합 성립 ──
        [Test]
        public void ComboRecipe_AllCurePotion_H1PlusH2_ResolvesToRedHerbPair()
        {
            var recipes = GetBenchRecipes();
            var cure = recipes.FirstOrDefault(r => r.ResultId == "H1_H2");
            Assert.That(cure.ResultId, Is.EqualTo("H1_H2"),
                "만능 치유액 조합(H1 회복꽃 + H2 생명수뿌리)이 노출된다.");
            Assert.That(cure.ResultName, Is.EqualTo("만능 치유액"));
            CollectionAssert.AreEquivalent(new[] { "herb_red", "herb_red" }, cure.MatIds,
                "H1은 1:1 매핑(herb_red), H2는 회복성 폴백(herb_red) — 인벤 약초 조합 성립.");
        }

        // ── 핀 2: 매핑 리터럴 전역 1회 — UI 잔존 0건 + Core 번역기 존재 ──
        [Test]
        public void MappingTable_TranslatedToCoreOnly()
        {
            string alchemySource = System.IO.File.ReadAllText("Assets/Scripts/UI/Toolkit/AlchemyBenchUTK.cs");
            Assert.That(alchemySource, Does.Not.Contain("DbHerbToInventoryHerbId"),
                "구 매핑 테이블은 UI에 잔존하지 않는다(P4 테이블 → Core 이전).");
            Assert.That(alchemySource, Does.Contain("HerbIdTranslation"),
                "마약/조합 재료 번역은 Core 번역기로 위임한다.");

            string coreSource = System.IO.File.ReadAllText("Assets/Scripts/Core/Data/HerbIdTranslation.cs");
            Assert.That(coreSource, Does.Contain("DbHerbToInventoryHerbId"), "매핑 테이블은 Core에 존재한다.");
            Assert.That(coreSource, Does.Contain("TranslateDbHerbIdToInventoryHerbId"));
            foreach (string literal in new[]
            {
                "H1", "H6", "A1", "M2", "H7",
                "herb_red", "herb_green", "herb_purple", "herb_yellow", "herb_silver", "herb_yakcho",
            })
                Assert.That(coreSource, Does.Contain(literal), "매핑/폴백 앵커 리터럴: " + literal);

            string craftSource = System.IO.File.ReadAllText("Assets/Scripts/Core/CraftingHelper.cs");
            Assert.That(craftSource, Does.Contain("HerbIdTranslation.TranslateDbHerbIdToInventoryHerbId"),
                "CraftAlchemy 소비 id 교체가 Core 번역기를 사용한다.");
            Assert.That(craftSource, Does.Contain("TranslateHerbItemToInventoryId"),
                "소비 id 교체 블록이 CraftAlchemy 재료에 적용된다.");
        }

        private static System.Collections.Generic.IReadOnlyList<CraftBenchBaseUTK.BenchRecipe> GetBenchRecipes()
        {
            var instanceField = typeof(AlchemyBenchUTK).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic);
            var bench = (AlchemyBenchUTK)instanceField.GetValue(null);
            if (bench == null)
            {
                var ctor = typeof(AlchemyBenchUTK).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic,
                    null, System.Type.EmptyTypes, null);
                bench = (AlchemyBenchUTK)ctor.Invoke(null);
                instanceField.SetValue(null, bench);
            }
            var recipesProperty = typeof(CraftBenchBaseUTK).GetProperty("Recipes",
                BindingFlags.Instance | BindingFlags.NonPublic);
            return (System.Collections.Generic.IReadOnlyList<CraftBenchBaseUTK.BenchRecipe>)recipesProperty.GetValue(bench);
        }
    }
}
