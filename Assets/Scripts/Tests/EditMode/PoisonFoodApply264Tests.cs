using NUnit.Framework;
using ProjectName.Core;
using ProjectName.Core.Data;
using UnityEngine;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [264차] 독뿌리기 코어 회귀 테스트 — PoisonFoodSystem 판정/변환/재독·독약부재 가드.
    /// EditMode 규약: AddComponent Awake 미실행 → PlayerInventory는 컴포넌트 생성 + 리플렉션
    /// Instance/_slots 시딩(HerbIdPassthroughTests.EnsureInventory 선례).
    /// 슬롯 교체 실측(§): PlayerInventory에 슬롯 단위 setter가 없어 ApplyPoisonToSlot은 공개
    /// GetAllSlots() 라이브 배열 참조로 슬롯을 교체한다 — EditMode에서 동일 경로가 동작하므로
    /// 변환 검증이 가능하며(순수 로직 분리 불요), 한계는 "setter 부재 → 라이브 배열 교체 규약"이다.
    /// </summary>
    public class PoisonFoodApply264Tests
    {
        private PlayerInventory _inv;

        [SetUp]
        public void SetUp() => EnsureInventory();

        [TearDown]
        public void TearDown() => PlayerInventory.ResetInstance();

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

        private static PlayerInventory.ItemData MakeItem(string id, string displayName,
            PlayerInventory.ItemCategory category, int maxStack = 99)
            => new PlayerInventory.ItemData { id = id, displayName = displayName, category = category, maxStack = maxStack };

        private int FindSlotIndex(string itemId)
        {
            var slots = _inv.GetAllSlots();
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != null && slots[i].item != null && slots[i].item.id == itemId)
                    return i;
            return -1;
        }

        // ── (a) 독약 판정 원장 ──
        [Test]
        public void IsPoisonPotion_Catalog()
        {
            Assert.That(PoisonFoodSystem.IsPoisonPotion(MakeItem("potion_poison", "괴사 독약", PlayerInventory.ItemCategory.Potion)), Is.True,
                "괴사 독약(Potion)=true");
            Assert.That(PoisonFoodSystem.IsPoisonPotion(MakeItem("potion_cure", "해독제", PlayerInventory.ItemCategory.Potion)), Is.False,
                "해독제(Potion)=false — \"해독\" 제외 규약");
            Assert.That(PoisonFoodSystem.IsPoisonPotion(MakeItem("potion_stealth", "은신 물약", PlayerInventory.ItemCategory.Potion)), Is.False,
                "은신 물약(Potion)=false — \"독\" 미포함");
            Assert.That(PoisonFoodSystem.IsPoisonPotion(MakeItem("fruit_apple", "사과", PlayerInventory.ItemCategory.Food)), Is.False,
                "사과(Food)=false — 카테고리 게이트");
            Assert.That(PoisonFoodSystem.IsPoisonPotion(null), Is.False, "null 방어");
        }

        // ── (b) ApplyPoisonToSlot 변환 — 독 파생 교체 + 독약 1개 소모 ──
        [Test]
        public void ApplyPoisonToSlot_ConvertsFoodAndConsumesPotion()
        {
            Assert.IsTrue(_inv.AddItem(MakeItem("fruit_apple", "사과", PlayerInventory.ItemCategory.Food), 1), "사과 시딩");
            Assert.IsTrue(_inv.AddItem(MakeItem("potion_test_poison", "괴사 독약", PlayerInventory.ItemCategory.Potion, 10), 2), "독약 2개 시딩");
            int appleSlot = FindSlotIndex("fruit_apple");
            Assert.That(appleSlot, Is.GreaterThanOrEqualTo(0), "사과 슬롯 존재");
            int before = PoisonFoodSystem.CountPoisonPotions();
            Assert.That(before, Is.EqualTo(2), "독약 보유 사전 카운트");

            Assert.IsTrue(PoisonFoodSystem.ApplyPoisonToSlot(appleSlot, out string error), "변환 성공: " + error);

            var slots = _inv.GetAllSlots();
            var poisoned = slots[appleSlot].item;
            Assert.That(poisoned.id, Is.EqualTo("fruit_apple_poisoned"), "독 파생 id = 원본+_poisoned");
            Assert.That(poisoned.displayName, Is.EqualTo("독 든 사과"), "표시명 = 독 든 +원본");
            Assert.That(poisoned.category, Is.EqualTo(PlayerInventory.ItemCategory.Food), "카테고리 Food 유지");
            Assert.That(poisoned.maxStack, Is.EqualTo(1), "maxStack=1 계약");
            Assert.That(slots[appleSlot].count, Is.EqualTo(1), "교체 슬롯 수량 1");
            Assert.That(PoisonFoodSystem.CountPoisonPotions(), Is.EqualTo(before - 1), "독약 1개 소모");
            Assert.That(_inv.GetItemCount("potion_test_poison"), Is.EqualTo(1), "독약 잔여 1");
        }

        // ── (c) 이미 독 파생 슬롯 재독 방지 ──
        [Test]
        public void ApplyPoisonToSlot_RejectsAlreadyPoisoned()
        {
            Assert.IsTrue(_inv.AddItem(MakeItem("fruit_apple", "사과", PlayerInventory.ItemCategory.Food), 1), "사과 시딩");
            Assert.IsTrue(_inv.AddItem(MakeItem("potion_test_poison", "괴사 독약", PlayerInventory.ItemCategory.Potion, 10), 2), "독약 2개 시딩");
            int appleSlot = FindSlotIndex("fruit_apple");
            Assert.IsTrue(PoisonFoodSystem.ApplyPoisonToSlot(appleSlot, out _), "1차 변환 성공");

            Assert.IsFalse(PoisonFoodSystem.ApplyPoisonToSlot(appleSlot, out string error), "재독 시도 거부");
            Assert.That(error, Does.Contain("이미"), "사유 명시");
            Assert.That(PoisonFoodSystem.CountPoisonPotions(), Is.EqualTo(1), "거부 시 독약 미소모 유지");
        }

        // ── (d) 독약 부재 거부 + 무인벤 카운트 방어 ──
        [Test]
        public void ApplyPoisonToSlot_RejectsWithoutPoisonPotion()
        {
            // Instance 미생성(EditMode 무인벤) — CountPoisonPotions 방어 0.
            PlayerInventory.ResetInstance();
            Assert.That(PoisonFoodSystem.CountPoisonPotions(), Is.EqualTo(0), "무인벤 카운트 0 방어");
            EnsureInventory();

            Assert.IsTrue(_inv.AddItem(MakeItem("fruit_apple", "사과", PlayerInventory.ItemCategory.Food), 1), "사과만 시딩");
            int appleSlot = FindSlotIndex("fruit_apple");
            Assert.IsFalse(PoisonFoodSystem.ApplyPoisonToSlot(appleSlot, out string error), "독약 부재 거부");
            Assert.That(error, Does.Contain("독약"), "사유 명시");
            var slots = _inv.GetAllSlots();
            Assert.That(slots[appleSlot].item.id, Is.EqualTo("fruit_apple"), "거부 시 슬롯 원본 유지");
            Assert.That(slots[appleSlot].count, Is.EqualTo(1), "거부 시 수량 유지");
        }

        // ── 핀: 섭취 가드 소스 근거(ConsumableSystem.ConsumeFood 디시 조회 전 가드) ──
        [Test]
        public void ConsumeFood_PoisonGuard_SourcePin()
        {
            string source = System.IO.File.ReadAllText("Assets/Scripts/Core/Data/ConsumableSystem.cs");
            Assert.That(source, Does.Contain("PoisonFoodSystem.PoisonedSuffix"),
                "독파생 판정 공유 상수 사용 — 접미 리터럴 분산 금지");
            Assert.That(source, Does.Contain("ParseStatusId(\"Poisoning\")"), "Poisoning 직접 적용 경로 존재");
            Assert.That(source, Does.Contain("[PoisonFood] 독 든 음식 섭취"), "발화 로그 1행 규약");
        }
    }
}