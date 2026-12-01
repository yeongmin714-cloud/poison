using System.Linq;
using System.Reflection;
using NUnit.Framework;
using ProjectName.Core;
using ProjectName.Core.Data;
using ProjectName.UI.Toolkit;
using UnityEngine;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [DB 약초 exact-id passthrough] 핀 — 인벤 슬롯에 DB 약초 id 원문 아이템이 실존하면
    /// 조합(AlchemyBenchUTK.Recipes)/마약(ResolveDrugIngredientIds)/소비(CraftingHelper.
    /// TranslateHerbItemToInventoryId)가 번역을 생략하고 원문 id를 유지하는 분기의 존재와
    /// EditMode null 가드(PlayerInventory.Instance 미생성 → 기존 번역 경로 유지)를 검증한다.
    /// 슬롯 실존 판정은 인벤 슬롯 순회 기준이며 정적 정의 조회(GetItemById)와 무관 —
    /// DB 약초는 정적 정의 없이 애드혹 ItemData로 지급되므로 정의 조회로는 판정 불가.
    /// EditMode 규약: AddComponent Awake 미실행 → PlayerInventory는 컴포넌트 참조로 생성(DrugHerbMappingTests 선례).
    /// </summary>
    public class HerbIdPassthroughTests
    {
        private PlayerInventory _inv;

        [SetUp]
        public void SetUp() => EnsureInventory();

        [TearDown]
        public void TearDown()
        {
            PlayerInventory.ResetInstance();
        }

        private void EnsureInventory()
        {
            PlayerInventory.ResetInstance();
            var go = new GameObject("TestInventory");
            var inv = go.AddComponent<PlayerInventory>();
            _inv = inv;
            var instProp = typeof(PlayerInventory).GetProperty("Instance");
            if (instProp != null && instProp.GetValue(null) == null)
                instProp.SetValue(null, inv);
            if (inv.GetAllSlots() == null)
            {
                var f = typeof(PlayerInventory).GetField("_slots",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var maxF = typeof(PlayerInventory).GetField("_maxSlots",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                int max = maxF != null ? (int)maxF.GetValue(inv) : 30;
                f.SetValue(inv, new PlayerInventory.ItemSlot[max]);
            }
        }

        /// <summary>HerbPickup과 동일한 애드혹 DB 약초 ItemData 지급(DB id 원문).</summary>
        private void GiveDbHerb(string dbId)
        {
            var info = HerbDatabase.GetHerbInfo(dbId);
            Assert.That(info.id, Is.Not.Empty, "DB 약초 등록: " + dbId);
            Assert.IsTrue(_inv.AddItem(new PlayerInventory.ItemData
            {
                id = info.id,
                displayName = info.displayName,
                description = info.description,
                category = PlayerInventory.ItemCategory.Herb,
                maxStack = 20,
            }, 1), "지급 성공: " + dbId);
        }

        private static PlayerInventory.ItemData TranslateHerbItem(string dbId)
        {
            var method = typeof(CraftingHelper).GetMethod("TranslateHerbItemToInventoryId",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, "소비 id 교체 진입점 존재");
            var herbItem = new PlayerInventory.ItemData
            {
                id = dbId,
                displayName = HerbDatabase.GetHerbInfo(dbId).displayName,
                category = PlayerInventory.ItemCategory.Herb,
                maxStack = 20,
            };
            return (PlayerInventory.ItemData)method.Invoke(null, new object[] { herbItem });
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

        // ── 핀 1: 판정기 null 가드 + 슬롯 실존 판정 ──
        [Test]
        public void PassthroughPredicate_NullGuardAndSlotExistence()
        {
            // null 가드 — Instance 미생성(무인벤 EditMode) 판정 false → 호출부가 기존 번역 경로 유지.
            PlayerInventory.ResetInstance();
            Assert.That(HerbIdTranslation.InventoryContainsDbHerbId("A1"), Is.False,
                "무인벤(Instance null) passthrough 판정 false — 기존 번역 경로 유지");
            Assert.That(HerbIdTranslation.InventoryContainsDbHerbId(null), Is.False, "null id 방어");
            Assert.That(HerbIdTranslation.InventoryContainsDbHerbId(string.Empty), Is.False, "빈 id 방어");

            // 슬롯 실존 — 애드혹 DB 아이템 지급 시에만 true(정적 정의 조회와 무관).
            EnsureInventory();
            GiveDbHerb("A1");
            Assert.That(HerbIdTranslation.InventoryContainsDbHerbId("A1"), Is.True, "인벤 실존 DB id 판정 true");
            Assert.That(HerbIdTranslation.InventoryContainsDbHerbId("H1"), Is.False, "미보유 DB id 판정 false");
        }

        // ── 핀 2: 소비 id 교체 passthrough — 인벤 실존 DB id는 원문 유지, 미보유는 기존 번역 ──
        [Test]
        public void TranslateHerbItemToInventoryId_PassthroughWhenHeld()
        {
            GiveDbHerb("A1");
            var result = TranslateHerbItem("A1");
            Assert.That(result.id, Is.EqualTo("A1"), "인벤 실존 DB id — 원문 유지");
            Assert.That(result.displayName, Is.EqualTo(HerbDatabase.GetHerbInfo("A1").displayName),
                "표시명 DB 원문 유지(채집 지급과 정합)");
        }

        [Test]
        public void TranslateHerbItemToInventoryId_TranslatesWhenNotHeld()
        {
            // 인벤 비어 있음 — 기존 번역 경로 유지(무인벤/미보유 모두 기존 핀과 동일 결과).
            string expected = HerbIdTranslation.TranslateDbHerbIdToInventoryHerbId("A1");
            Assert.That(expected, Is.Not.Empty, "기존 번역 경로 성립");
            var result = TranslateHerbItem("A1");
            Assert.That(result.id, Is.EqualTo(expected), "미보유 DB id — 기존 번역 경로 유지");
            Assert.That(result.displayName, Is.EqualTo(PlayerInventory.GetItemById(expected).displayName),
                "번역 시 표시명은 인벤 아이템 값(기존 동작 유지)");
        }

        // ── 핀 3: 조합/마약 레시피 노출 passthrough — 보유 DB id 원문 + 미보유 번역 유지 ──
        [Test]
        public void Recipes_PassthroughHeldDbHerb_KeepsOriginalId()
        {
            var comboKey = HerbComboDatabase.AllCombos.Keys.First();
            int sep = comboKey.IndexOf('_');
            Assume.That(sep, Is.GreaterThan(0), "조합 키 형식(재료쌍)");
            var comboDb1 = comboKey.Substring(0, sep);
            var comboDb2 = comboKey.Substring(sep + 1);
            Assume.That(comboDb1, Is.Not.EqualTo(comboDb2), "조합 키는 상이 재료쌍");
            GiveDbHerb(comboDb1);

            var drug = DrugDatabase.All.First(d => d.Stage >= 1 && d.Stage <= 9);
            var drugDbIds = drug.Ingredients.Split('+')
                .Select(s => HerbDatabase.GetHerbInfoByDisplayName(s.Trim()).id).ToArray();
            Assume.That(drugDbIds.Length, Is.InRange(2, 3), "약물 재료 2~3");
            Assume.That(drugDbIds, Has.None.Empty, "약물 재료명 DB 등록");
            Assume.That(drugDbIds.Distinct().Count(), Is.EqualTo(drugDbIds.Length), "약물 재료 상이");
            GiveDbHerb(drugDbIds[0]);

            var recipes = GetBenchRecipes();

            // 조합 경로 — 보유 DB id는 원문, 미보유는 기존 번역 유지.
            var combo = recipes.First(r => r.ResultId == comboKey);
            CollectionAssert.AreEquivalent(
                new[] { comboDb1, HerbIdTranslation.TranslateDbHerbIdToInventoryHerbId(comboDb2) },
                combo.MatIds, "조합 경로 passthrough — 보유 DB id 원문 + 미보유 번역 유지");

            // 마약 경로 — 지급한 재료는 원문, 나머지는 기존 번역 유지.
            var held = new System.Collections.Generic.HashSet<string> { comboDb1, drugDbIds[0] };
            var drugRecipe = recipes.First(r => r.ResultId == "drug_" + drug.Stage.ToString("D2"));
            var expected = drugDbIds.Select(id => held.Contains(id)
                ? id
                : HerbIdTranslation.TranslateDbHerbIdToInventoryHerbId(id)).ToArray();
            Assert.That(drugRecipe.MatIds, Does.Contain(drugDbIds[0]), "마약 경로 passthrough 발화");
            CollectionAssert.AreEquivalent(expected, drugRecipe.MatIds,
                "마약 경로 passthrough — 보유 DB id 원문 + 미보유 번역 유지");
        }

        // ── 핀 4: passthrough 분기 존재 + null 가드 소스 핀 ──
        [Test]
        public void PassthroughBranch_SourcePins()
        {
            string translationSource = System.IO.File.ReadAllText("Assets/Scripts/Core/Data/HerbIdTranslation.cs");
            Assert.That(translationSource, Does.Contain("InventoryContainsDbHerbId"),
                "passthrough 판정기 존재(Core 단일 진실 공급원)");
            Assert.That(translationSource, Does.Contain("PlayerInventory.Instance"),
                "null 가드 — Instance 미생성 시 false(기존 번역 경로 유지)");
            Assert.That(translationSource, Does.Contain("GetAllSlots() == null"),
                "슬롯 미초기화 가드 — 판정기 자체 방어");

            string craftSource = System.IO.File.ReadAllText("Assets/Scripts/Core/CraftingHelper.cs");
            Assert.That(craftSource, Does.Contain("InventoryContainsDbHerbId(herbItem.id)"),
                "소비 id 교체 passthrough 분기 존재");
            Assert.That(craftSource, Does.Contain("TranslateHerbItemToInventoryId"),
                "기존 번역 진입점 공존(기존 핀 유지)");

            string alchemySource = System.IO.File.ReadAllText("Assets/Scripts/UI/Toolkit/AlchemyBenchUTK.cs");
            Assert.That(alchemySource, Does.Contain("InventoryContainsDbHerbId(herb.id)"),
                "마약 경로 passthrough 분기 존재");
            Assert.That(alchemySource, Does.Contain("InventoryContainsDbHerbId(pair[0])"),
                "조합 경로 passthrough 분기(재료 1)");
            Assert.That(alchemySource, Does.Contain("InventoryContainsDbHerbId(pair[1])"),
                "조합 경로 passthrough 분기(재료 2)");
            Assert.That(alchemySource, Does.Contain("HerbIdTranslation"),
                "번역 위임 경로 공존(기존 핀 유지)");
        }
    }
}
