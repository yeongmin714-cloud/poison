using System.Linq;
using System.Reflection;
using NUnit.Framework;
using ProjectName.Core;
using ProjectName.UI.Toolkit;
using UnityEngine;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// P4 — 약초→약물 크래프트 매핑 수리 핀 (2건 수준).
    /// (1) 마약 레시피 재료가 실제 인벤 약초 아이템 id로 번역되어 노출된다 —
    ///     배치/검증/소비 체인이 인벤 아이템에서 끝나는 것의 전제(매핑 테이블 존재의 행위 증명).
    /// (2) TryCraftDrug 재료 검증·소비 — 매핑된 인벤 약초를 실제로 소모하고, 부족 시 보존한다.
    /// EditMode 규약: AddComponent Awake 미실행 → PlayerInventory는 컴포넌트 참조로 생성(CraftBenchTests 선례).
    /// </summary>
    public class DrugHerbMappingTests
    {
        private PlayerInventory _inv;

        [SetUp]
        public void SetUp()
        {
            PlayerInventory.ResetInstance();
            var go = new GameObject("TestInventory");
            _inv = go.AddComponent<PlayerInventory>();
            var instProp = typeof(PlayerInventory).GetProperty("Instance");
            if (instProp != null && instProp.GetValue(null) == null)
                instProp.SetValue(null, _inv);
            if (_inv.GetAllSlots() == null)
            {
                var f = typeof(PlayerInventory).GetField("_slots",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var maxF = typeof(PlayerInventory).GetField("_maxSlots",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                int max = maxF != null ? (int)maxF.GetValue(_inv) : 30;
                f.SetValue(_inv, new PlayerInventory.ItemSlot[max]);
            }
        }

        [TearDown]
        public void TearDown()
        {
            PlayerInventory.ResetInstance();
        }

        private void Give(string itemId, int count)
        {
            var item = PlayerInventory.GetItemById(itemId);
            Assert.IsNotNull(item, $"인벤 약초 아이템 존재: {itemId}");
            Assert.IsTrue(_inv.AddItem(item, count));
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

        // ── 핀 1: 매핑 테이블 존재(행위 증명) — 마약 레시피 재료 = 실제 인벤 약초 아이템 ──
        [Test]
        public void DrugRecipes_IngredientsTranslateToRealInventoryHerbItems()
        {
            var recipes = GetBenchRecipes();
            for (int stage = 1; stage <= 9; stage++)
            {
                string id = "drug_" + stage.ToString("D2");
                var recipe = recipes.FirstOrDefault(r => r.ResultId == id);
                Assert.That(recipe.ResultId, Is.Not.Null, "마약 레시피 노출: " + id);
                Assert.That(recipe.MatIds, Has.Length.EqualTo(2));
                foreach (string herbId in recipe.MatIds)
                {
                    var item = PlayerInventory.GetItemById(herbId);
                    Assert.That(item, Is.Not.Null, "매핑 재료는 실제 인벤 아이템이어야 한다: " + herbId);
                    Assert.That(item.category, Is.EqualTo(PlayerInventory.ItemCategory.Herb), herbId);
                }
            }

            // 단계 1 설계 핀 — 정신성 앵커(황혼초) + 범용 기본 약초 조합(속성 폴백 규칙의 대표 결과).
            var stage1 = recipes.First(r => r.ResultId == "drug_01");
            CollectionAssert.AreEquivalent(new[] { "herb_yellow", "herb_yakcho" }, stage1.MatIds);
            Assert.That(recipes.Any(r => r.ResultId == "drug_10"), Is.False,
                "정의되지 않은 특수 재료 단계는 제작 목록에 노출되지 않는다.");
        }

        // ── 핀 2: 약초 지급 연결 — 검증 통과 시 소비, 부족 시 보존 ──
        [Test]
        public void TryCraftDrug_VerifiesAndConsumesMappedInventoryHerbs()
        {
            var method = typeof(AlchemyBenchUTK).GetMethod("TryCraftDrug", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            var recipe = new CraftBenchBaseUTK.BenchRecipe
            {
                ResultId = "drug_01",
                MatIds = new[] { "herb_yellow", "herb_yakcho" },
            };

            // 부족 — 검증 실패, 재료 보존(소비 없음).
            Give("herb_yakcho", 1);
            var insufficientArgs = new object[] { recipe, null };
            Assert.That((bool)method.Invoke(null, insufficientArgs), Is.False, "재료 부족 시 제작 거부");
            Assert.That(_inv.GetItemCount("herb_yakcho"), Is.EqualTo(1), "실패 시 재료 보존");

            // 충분 — 검증 통과 → 매핑 재료 소비 → 약물 결과 지급(확정 성공 경로, 재료 부족 메시지 없음).
            Give("herb_yellow", 1);
            var successArgs = new object[] { recipe, null };
            Assert.That((bool)method.Invoke(null, successArgs), Is.True);
            Assert.That((string)successArgs[1], Does.Not.Contain("재료 부족"));
            Assert.That(_inv.GetItemCount("herb_yellow"), Is.EqualTo(0), "매핑 재료 소비");
            Assert.That(_inv.GetItemCount("herb_yakcho"), Is.EqualTo(0), "매핑 재료 소비");
            Assert.That(_inv.GetItemCount("drug_01"), Is.EqualTo(1), "약물 결과 지급");
        }
    }
}
