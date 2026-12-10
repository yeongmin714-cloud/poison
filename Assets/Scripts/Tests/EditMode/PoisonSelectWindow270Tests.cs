using NUnit.Framework;
using ProjectName.Core;
using ProjectName.Core.Data;
using UnityEngine;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [270차] 독약 선택 창 신설 회귀 테스트 — 367:2 소스계약 핀 + PoisonFoodSystem 독약 지정 오버로드 행동.
    /// 창 토큰은 소스계약 핀(File.ReadAllText — ConsumableSystem_PoisonGuard_SourcePin 선례)으로 고정하고,
    /// 행동 검증은 EditMode 안전 영역인 Core.Data 오버로드에 집중한다(UI Toolkit 개방은 런타임 UIRoot 의존).
    /// 오버로드 행동 테스트는 PoisonFoodApply264Tests의 ResetInstance/픽스처 패턴을 복제한다.
    /// </summary>
    public class PoisonSelectWindow270Tests
    {
        private PlayerInventory _inv;

        private const string WindowSource = "Assets/Scripts/UI/Toolkit/PoisonSelectWindowUTK.cs";
        private const string SystemSource = "Assets/Scripts/Core/Data/PoisonFoodSystem.cs";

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

        // ── (a) 소스계약 핀 — 367:2 창 토큰(600×226/r12/선택 슬롯 2색) ──
        [Test]
        public void Window367Tokens_SourcePin()
        {
            string src = System.IO.File.ReadAllText(WindowSource);
            Assert.That(src, Does.Contain("WinW = 600f"), "창 폭 600(367:2)");
            Assert.That(src, Does.Contain("WinH = 226f"), "창 높이 226(367:2)");
            Assert.That(src, Does.Contain("WinRadius = 12f"), "창 r12(367:2)");
            Assert.That(src, Does.Contain("0x23, 0x37, 0x4D"), "선택 슬롯 fill #23374D(367:2)");
            Assert.That(src, Does.Contain("0x58, 0xA6, 0xFF"), "선택 슬롯 stroke #58A6FF@1.00(367:2)");
        }

        // ── (b) 소스계약 핀 — 페이징 5칸 + 슬롯 비선택 토큰 ──
        [Test]
        public void WindowPagingTokens_SourcePin()
        {
            string src = System.IO.File.ReadAllText(WindowSource);
            Assert.That(src, Does.Contain("PageSize = 5"), "페이징 5칸/페이지(367:2)");
            Assert.That(src, Does.Contain("0x20, 0x26, 0x2E"), "비선택 슬롯 fill #20262E(367:2)");
            Assert.That(src, Does.Contain("음식에 사용할 독약을 선택하세요"), "안내 문장 원장(§5)");
            Assert.That(src, Does.Contain("UTKWindowBase"), "UTKWindowBase 상속(PoisonFoodWindowUTK 선례 구조)");
        }

        // ── (c) 소스계약 핀 — 진입점/데이터 소스/보유 0개 개방 거부 가드 ──
        [Test]
        public void WindowEntryAndGuard_SourcePin()
        {
            string src = System.IO.File.ReadAllText(WindowSource);
            Assert.That(src, Does.Contain("public static void Open(Vector2 anchorScreenPos, System.Action<int> onSelected)"),
                "정적 진입점 시그니처(앵커 + 선택 콜백)");
            Assert.That(src, Does.Contain("PoisonFoodSystem.IsPoisonPotion"), "독약 판정 단일 소스(Core.Data 공유 계약)");
            Assert.That(src, Does.Contain("개방 거부 — 보유 독약 없음"), "보유 0개 개방 거부 가드(로그 1행 — 호출부 가드 이중 방어)");
        }

        // ── (d) 소스계약 핀 — 독약 지정 오버로드 시그니처 + 기존 2-arg 무손상 ──
        [Test]
        public void OverloadSignature_SourcePin()
        {
            string src = System.IO.File.ReadAllText(SystemSource);
            Assert.That(src, Does.Contain("public static bool ApplyPoisonToSlot(int slotIndex, int poisonSlotIndex, out string error)"),
                "[270차] 독약 지정 오버로드 시그니처");
            Assert.That(src, Does.Contain("public static bool ApplyPoisonToSlot(int slotIndex, out string error)"),
                "기존 2-arg 경로 유지(PoisonFoodApply264Tests/기존 호출부 무손상)");
        }

        // ── (e) 오버로드 행동 — 지정 독약 슬롯 소모(자동 선택 첫 독약과 구별) ──
        [Test]
        public void ApplyPoisonToSlot_SpecifiedSlot_ConsumesThatPoison()
        {
            // 시딩 순서 = 슬롯 순서 — 괴사 독약(A)이 먼저, 맹독 포션(B)이 나중 슬롯.
            // 2-arg 자동 경로라면 A가 소모되므로, B 지정 성공 = 지정 경로 실증.
            Assert.IsTrue(_inv.AddItem(MakeItem("fruit_apple", "사과", PlayerInventory.ItemCategory.Food), 1), "사과 시딩");
            Assert.IsTrue(_inv.AddItem(MakeItem("potion_a", "괴사 독약", PlayerInventory.ItemCategory.Potion, 10), 3), "독약 A 3개 시딩");
            Assert.IsTrue(_inv.AddItem(MakeItem("potion_b", "맹독 포션", PlayerInventory.ItemCategory.Potion, 10), 1), "독약 B 1개 시딩");

            int appleSlot = FindSlotIndex("fruit_apple");
            int bSlot = FindSlotIndex("potion_b");
            Assert.That(appleSlot, Is.GreaterThanOrEqualTo(0), "사과 슬롯 존재");
            Assert.That(bSlot, Is.GreaterThan(appleSlot), "지정 대상 B가 자동 선택 대상 A보다 뒤 슬롯");

            Assert.IsTrue(PoisonFoodSystem.ApplyPoisonToSlot(appleSlot, bSlot, out string error), "지정 변환 성공: " + error);

            var slots = _inv.GetAllSlots();
            Assert.That(slots[appleSlot].item.id, Is.EqualTo("fruit_apple_poisoned"), "독 파생 id = 원본+_poisoned");
            Assert.That(_inv.GetItemCount("potion_b"), Is.EqualTo(0), "지정 독약 B 소모");
            Assert.That(_inv.GetItemCount("potion_a"), Is.EqualTo(3), "미지정 독약 A 무소모 — 지정 경로 실증");
            Assert.That(PoisonFoodSystem.CountPoisonPotions(), Is.EqualTo(3), "독약 잔여 = A 3개");
        }

        // ── (f) 오버로드 행동 — 무효 인덱스 거부 + error 사유 ──
        [Test]
        public void ApplyPoisonToSlot_SpecifiedSlot_RejectsInvalidIndex()
        {
            Assert.IsTrue(_inv.AddItem(MakeItem("fruit_apple", "사과", PlayerInventory.ItemCategory.Food), 1), "사과 시딩");
            Assert.IsTrue(_inv.AddItem(MakeItem("potion_a", "괴사 독약", PlayerInventory.ItemCategory.Potion, 10), 2), "독약 시딩");
            int appleSlot = FindSlotIndex("fruit_apple");

            // 범위 초과 — 거부 + error 사유 + 슬롯 무손상
            Assert.IsFalse(PoisonFoodSystem.ApplyPoisonToSlot(appleSlot, 999, out string rangeError), "범위 초과 거부");
            Assert.That(rangeError, Does.Contain("독약"), "사유 명시(범위)");
            Assert.IsFalse(PoisonFoodSystem.ApplyPoisonToSlot(appleSlot, -1, out var negativeError), "음수 인덱스 거부");
            Assert.That(negativeError, Is.Not.Empty, "사유 명시(음수)");

            // 음식 슬롯 지정 — IsPoisonPotion 가드 거부
            Assert.IsFalse(PoisonFoodSystem.ApplyPoisonToSlot(appleSlot, appleSlot, out string notPoisonError), "음식 슬롯 지정 거부");
            Assert.That(notPoisonError, Does.Contain("독약"), "사유 명시(비독약)");

            var slots = _inv.GetAllSlots();
            Assert.That(slots[appleSlot].item.id, Is.EqualTo("fruit_apple"), "거부 시 슬롯 원본 유지");
            Assert.That(_inv.GetItemCount("potion_a"), Is.EqualTo(2), "거부 시 독약 미소모");
        }
    }
}
