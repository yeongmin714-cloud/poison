using ProjectName.Core;
using UnityEngine;

namespace ProjectName.Core.Data
{
    /// <summary>
    /// [264차] 독뿌리기 코어 — 인벤의 독약(Potion) 1개를 소모해 음식 슬롯을 독 파생으로 교체하는 순수 로직.
    /// Core.Data 계층 — Systems/UI 직접 참조 금지(asmdef 규약) 준수.
    /// 판정 원장(264 브리프 §3): 독약 = Potion 카테고리 && displayName "독" 포함 && "해독" 미포함.
    /// 독 파생 규약: id = 원본 + "_poisoned", displayName = "독 든 " + 원본, category = Food, maxStack = 1.
    /// ConsumableSystem.ConsumeFood의 섭취 가드가 같은 접미로 분기하므로 접미는 공유 상수(PoisonedSuffix)로 단일화한다.
    /// 슬롯 교체 실측(§ 한계): PlayerInventory에 슬롯 단위 setter API가 없다 — 공개 GetAllSlots()가
    /// 라이브 배열 참조를 반환하므로 해당 배열로 슬롯 엔트리를 교체하고, 독약 소모는 기존
    /// RemoveItem(id, 1)(OnInventoryChanged 발화) 경로를 사용한다. 슬롯 엔트리 생성 형태는
    /// PlayerInventory.AddItem 내부의 new ItemSlot{ item, count, currentDurability }와 동일하게 유지한다.
    /// </summary>
    public static class PoisonFoodSystem
    {
        /// <summary>독 파생 음식 id 접미사 — 파생 생성(본 클래스)과 섭취 가드(ConsumableSystem)의 공유 계약.</summary>
        public const string PoisonedSuffix = "_poisoned";

        /// <summary>독약 판정 — Potion 카테고리 && displayName에 "독" 포함 && "해독" 미포함(264 브리프 §3 원장).</summary>
        public static bool IsPoisonPotion(PlayerInventory.ItemData item)
        {
            if (item == null) return false;
            string name = item.displayName ?? "";
            return item.category == PlayerInventory.ItemCategory.Potion
                && name.Contains("독")
                && !name.Contains("해독");
        }

        /// <summary>인벤 전 슬롯 스캔 독약 보유 개수 합계 — Instance/슬롯 미초기화(EditMode 등)면 0.</summary>
        public static int CountPoisonPotions()
        {
            var inv = PlayerInventory.Instance;
            if (inv == null) return 0;
            var slots = inv.GetAllSlots();
            if (slots == null) return 0;   // HerbIdTranslation과 동일한 슬롯 미초기화 가드 규약
            int total = 0;
            foreach (var slot in slots)
            {
                if (slot != null && slot.item != null && slot.count > 0 && IsPoisonPotion(slot.item))
                    total += slot.count;
            }
            return total;
        }

        /// <summary>
        /// 지정 슬롯의 음식을 독 파생으로 교체하고 독약 1개를 소모한다(첫 독약 자동 선택 — [264차] 기존 경로 유지).
        /// 성공 true / 실패 false + error 사유(호출측 UI 표시용).
        /// [270차] 독약 지정이 필요하면 오버로드 ApplyPoisonToSlot(slotIndex, poisonSlotIndex, out error) 사용.
        /// </summary>
        public static bool ApplyPoisonToSlot(int slotIndex, out string error)
        {
            error = null;
            if (!TryResolveFoodSlot(slotIndex, out var inv, out var slots, out var slot, out error)) return false;

            // 독약 소모 대상 — 첫 번째 독약 슬롯(판정은 IsPoisonPotion 단일 소스)
            PlayerInventory.ItemSlot poisonSlot = null;
            foreach (var s in slots)
            {
                if (s != null && s.item != null && s.count > 0 && IsPoisonPotion(s.item)) { poisonSlot = s; break; }
            }
            if (poisonSlot == null) { error = "독약 보유 없음"; return false; }

            return ApplyPoisonCore(inv, slots, slotIndex, poisonSlot, out error);
        }

        /// <summary>
        /// [270차] 독약 지정 오버로드 — poisonSlotIndex로 소모할 독약 슬롯을 직접 지정한다(독약 선택 창 경유).
        /// 가드: 범위 + IsPoisonPotion + count > 0 → 기존 본체 로직(ApplyPoisonCore) 재사용.
        /// 성공 true / 실패 false + error 사유(호출측 UI 표시용).
        /// </summary>
        public static bool ApplyPoisonToSlot(int slotIndex, int poisonSlotIndex, out string error)
        {
            error = null;
            if (!TryResolveFoodSlot(slotIndex, out var inv, out var slots, out var slot, out error)) return false;

            if (poisonSlotIndex < 0 || poisonSlotIndex >= slots.Length)
            {
                error = $"독약 슬롯 인덱스 범위 초과({poisonSlotIndex})";
                return false;
            }
            var poisonSlot = slots[poisonSlotIndex];
            if (poisonSlot == null || poisonSlot.item == null || poisonSlot.count <= 0 || !IsPoisonPotion(poisonSlot.item))
            {
                error = $"지정 슬롯({poisonSlotIndex}) 독약 아님";
                return false;
            }

            return ApplyPoisonCore(inv, slots, slotIndex, poisonSlot, out error);
        }

        /// <summary>[270차] 공용 전단 가드 — 인벤/슬롯/음식 대상 유효성(기존 2-arg 본체 L54~65 검사 이관, 문자열 계약 동일).</summary>
        private static bool TryResolveFoodSlot(int slotIndex, out PlayerInventory inv,
            out PlayerInventory.ItemSlot[] slots, out PlayerInventory.ItemSlot slot, out string error)
        {
            inv = null;
            slots = null;
            slot = null;
            error = null;
            inv = PlayerInventory.Instance;
            if (inv == null) { error = "PlayerInventory.Instance 없음"; return false; }
            slots = inv.GetAllSlots();
            if (slots == null) { error = "인벤 슬롯 미초기화"; return false; }
            if (slotIndex < 0 || slotIndex >= slots.Length) { error = $"슬롯 인덱스 범위 초과({slotIndex})"; return false; }

            slot = slots[slotIndex];
            if (slot == null || slot.item == null) { error = "빈 슬롯"; return false; }
            if (string.IsNullOrEmpty(slot.item.id)) { error = "id 없는 아이템"; return false; }
            if (slot.item.id.Contains(PoisonedSuffix)) { error = "이미 독 든 음식"; return false; }   // 재독 방지
            if (slot.item.category != PlayerInventory.ItemCategory.Food) { error = "음식이 아닌 슬롯"; return false; }
            return true;
        }

        /// <summary>[270차] 공용 본체 — 독 파생 교체 + 지정 독약 슬롯 1개 소모(기존 L75~108 로직 불변 이관).</summary>
        private static bool ApplyPoisonCore(PlayerInventory inv, PlayerInventory.ItemSlot[] slots,
            int slotIndex, PlayerInventory.ItemSlot poisonSlot, out string error)
        {
            error = null;

            // 독 파생 ItemData — 계약 4필드(id/displayName/category/maxStack) 교체, 나머지는 원본 승계
            // (아이콘/설명/rarity 유지 → UI 표시 연속성. 재독 방지 가드가 파생 id 중복을 차단한다)
            var slot = slots[slotIndex];
            var original = slot.item;
            var poisoned = new PlayerInventory.ItemData
            {
                id = original.id + PoisonedSuffix,
                displayName = "독 든 " + original.displayName,
                description = original.description,
                category = PlayerInventory.ItemCategory.Food,
                icon = original.icon,
                maxStack = 1,
                maxDurability = original.maxDurability,
                rarity = original.rarity,
                effects = original.effects,
                basePrice = original.basePrice,
            };

            // 독약 1개 소모 — 기존 RemoveItem 경로(OnInventoryChanged 발화 → 핫바 즉시 갱신 선례 [193차])
            inv.RemoveItem(poisonSlot.item.id, 1);

            // 슬롯 교체 — GetAllSlots() 라이브 배열에 AddItem 내부와 동일 형태의 신규 엔트리 대입.
            // maxStack=1 계약으로 교체 슬롯 수량은 1 — 원본 슬롯에 잔여 스택(count>1)이 있으면
            // 기존 AddItem으로 원본 아이템을 되돌려 무손실 유지한다(교체 후 재추가이므로 파생 슬롯과 병합되지 않는다).
            int remainder = slot.count - 1;
            slots[slotIndex] = new PlayerInventory.ItemSlot
            {
                item = poisoned,
                count = 1,
                currentDurability = poisoned.maxDurability,
            };
            if (remainder > 0)
                inv.AddItem(original, remainder);

            Debug.Log($"[PoisonFood] 슬롯 {slotIndex} 독 뿌리기 — {poisoned.displayName} 생성(원본 {original.displayName}, 독약 {poisonSlot.item.displayName} 1개 소모)");
            return true;
        }
    }
}