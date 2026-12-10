using UnityEngine;
using ProjectName.Core;
#pragma warning disable 0414

namespace ProjectName.Core.Data
{
    /// <summary>
    /// Consumable system: applies effects of food items when consumed.
    /// </summary>
    public static class ConsumableSystem
    {
        /// <summary>[P4] 아이템 섭취 발화 — 생선/음식 허기 회복 등 Systems 연계용.</summary>
        public static event System.Action<PlayerInventory.ItemData> ItemConsumed;
        /// <summary>Systems가 등록 — true 반환 시 기본 소비를 건너뛰고 호출측이 처리.</summary>
        public static System.Func<PlayerInventory.ItemData, bool> PreUseOverride;
        /// <summary>
        /// Use (consume) an item from inventory.
        /// </summary>
        /// <param name="item">ItemData to consume</param>
        public static void UseItem(PlayerInventory.ItemData item)
        {
            if (item == null)
            {
                Debug.LogWarning("[ConsumableSystem] Trying to use null item.");
                return;
            }

            // [GasCloud] 분사기 장착+물약 장전 시 물약 사용을 가스 구름 전개로 대체 (Systems가 등록)
            if (PreUseOverride != null && PreUseOverride(item))
                return;

            // Food 또는 Potion 카테고리 모두 허용 (Phase 34: 은신 물약/진정제 등)
            // [P4] 섭취 이벤트 발화 — Systems(HungerSystem)가 구독해 허기 회복(Core→Systems 참조 금지 규약)
            ItemConsumed?.Invoke(item);
            if (item.category == PlayerInventory.ItemCategory.Food)
            {
                ConsumeFood(item);
            }
            else if (item.category == PlayerInventory.ItemCategory.Potion || item.category == PlayerInventory.ItemCategory.Drug)
            {
                ConsumePotion(item);
            }
            else if (item.category == PlayerInventory.ItemCategory.Herb)
            {
                // [U8 수리] 약초 사용 — 기본 치료 25HP (치유초 등)
                HealPlayer(25f);
                PlayDrinkAnimation();
                Debug.Log($"[ConsumableSystem] 약초 사용 — 25 HP 회복 ({item.displayName})");
            }
            else
            {
                Debug.LogWarning($"[ConsumableSystem] Item {item.displayName} is not consumable (category {item.category}).");
            }
        }

        /// <summary>
        /// Food 아이템 소비.
        /// </summary>
        private static void ConsumeFood(PlayerInventory.ItemData item)
        {
            // [264차] 독 든 음식 섭취 가드 — 디시(DB) 조회 전 차단(PoisonFoodSystem 독파생 id 접미 규약).
            // DishDatabase 효과 대신 Poisoning 상태이상을 직접 적용한다. 지속시간 12f 근거:
            //   - PlayerStatusEffectSystem.PoisoningDuration = 12f(§2 정의치, DefaultDurationOf 폴백원)
            //   - 기존 Poisoning 적용 선례 전부 명시 12f: GasCloudLauncher.cs:143 / CombatantStatusEffectSystem.cs:78
            if (item.id != null && item.id.Contains(PoisonFoodSystem.PoisonedSuffix))
            {
                StatusInvoke("AddEffect", ParseStatusId("Poisoning"), 12f);   // [264차] 위 근거 행의 12f
                Debug.Log("[PoisonFood] 독 든 음식 섭취 — Poisoning 적용");
                PlayDrinkAnimation();   // 기존 ConsumeFood 섭취 발화(먹는 행위 연출)와 동일 유지
                return;
            }

            // Get dish info to retrieve effect
            var dish = DishDatabase.GetDishInfoByName(item.displayName);
            if (dish == null)
            {
                Debug.LogWarning($"[ConsumableSystem] Could not find dish info for {item.displayName}.");
                return;
            }

            ApplyEffect(dish.Effect);
            StatusInvoke("CureMeal");        // [63-B] 식사 — 허기 해제
            StatusInvoke("MarkMealTime");    // [63-B] 허기 적산 리셋(발동 한계 6 게임시간 — [270차])
            Debug.Log($"[ConsumableSystem] Consumed {item.displayName}. Effect: {dish.Effect}");
            PlayDrinkAnimation();
        }

        /// <summary>
        /// Potion/Drug 아이템 소비 (Phase 34: 은신 물약, 진정제 등).
        /// </summary>
        private static void ConsumePotion(PlayerInventory.ItemData item)
        {
            // Potion 효과는 item.displayName 기반으로 처리
            string itemName = item.displayName ?? "";
            string effect = item.effects ?? "";

            Debug.Log($"[ConsumableSystem] Consumed potion: {itemName}");
            PlayDrinkAnimation();

            // [63-B] 붕대 — 출혈/감염 치료(문자열 매칭 선배선 — 아이템 정의 부재 실측)
            if (itemName.Contains("붕대") || effect.Contains("붕대"))
            {
                StatusInvoke("RemoveEffect", ParseStatusId("Bleeding"));
                StatusInvoke("RemoveEffect", ParseStatusId("Infection"));
                StatusInvoke("RemoveEffect", ParseStatusId("Fracture"));   // [63-C] 부목(붕대 재사용) — 골절 해제 정합(계획서 §2)
                return;
            }

            // [63-B] 술/취기 — 트레이드오프(공격+ / 이속−·콤보 누락)
            if (itemName.Contains("술") || itemName.Contains("취기") || effect.Contains("취기"))
            {
                StatusInvoke("AddEffect", ParseStatusId("Drunkenness"), 25f);
                return;
            }

            // 은신 물약: 10초 반투명 + 발소음 제로
            if (itemName.Contains("은신") || effect.Contains("은신"))
            {
                ApplyStealthInvisibility();
                return;
            }

            // 진정제: NPC 행동불능 (direct effect, no buff)
            if (itemName.Contains("진정제") || effect.Contains("진정제"))
            {
                ApplySedative();
                StatusInvoke("RemoveEffect", ParseStatusId("Terror"));   // [63-B] 공포 해제
                return;
            }

            // 기존 Potion/Drug 효과 (효과 문자열 기반)
            if (!string.IsNullOrEmpty(effect))
            {
                ApplyEffect(effect);
            }
        }

        /// <summary>
        /// 음료 훅: 소비(Food/Potion/Drug) 성공 시 플레이어 Drink 클립 발화.
        /// Core.Data → Systems 직접 참조 불가(asmdef) → BroadcastMessage로 우회.
        /// </summary>
        private static void PlayDrinkAnimation()
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) return;
            player.BroadcastMessage("TriggerDrink", SendMessageOptions.DontRequireReceiver);
        }

        /// <summary>
        /// 은신 물약 효과: 10초 반투명 + 발소음 제로.
        /// </summary>
        private static void ApplyStealthInvisibility()
        {
            if (BuffManager.Instance != null)
            {
                BuffManager.Instance.AddBuff("StealthInvisibility", 1f, 10f);
                Debug.Log("[ConsumableSystem] 🕵️ 은신 물약 효과 적용! 10초간 반투명 + 발소음 제로");
            }
            else
            {
                Debug.LogWarning("[ConsumableSystem] BuffManager not found for stealth potion.");
            }
        }

        /// <summary>
        /// 진정제 효과: 주변 NPC 5초 행동불능.
        /// </summary>
        private static void ApplySedative()
        {
            // 진정제 효과는 Systems 어셈블리의 NPCAwarenessSystem과 연동 필요
            // Core.Data → Systems 직접 참조 불가 → GameManager 이벤트로 우회
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) return;

            Debug.Log("[ConsumableSystem] 💊 진정제 사용! (NPCAwarenessSystem.ForcePeace 호출 필요 — GameManager 이벤트로 연동)");
        }

        private static void ApplyEffect(string effect)
        {
            if (string.IsNullOrEmpty(effect))
            {
                Debug.LogWarning("[ConsumableSystem] Empty effect — no effect applied.");
                return;
            }

            // Heal effects
            if (effect.Contains("체력 회복") || effect.Contains("재생") || effect.Contains("치유"))
            {
                // Heal a flat amount; could be scaled based on dish but we keep simple.
                HealPlayer(25f);
                Debug.Log("[ConsumableSystem] Applied heal 25 HP.");
                return;
            }

            // Attack boost
            if (effect.Contains("공격력"))
            {
                if (BuffManager.Instance != null)
                {
                    BuffManager.Instance.AddBuff("AttackUp", 5f, 10f);
                    Debug.Log("[ConsumableSystem] Attack increase buff added (+5 attack for 10s).");
                }
                else
                {
                    Debug.LogWarning("[ConsumableSystem] BuffManager instance not found.");
                }
                return;
            }

            // Defense boost
            if (effect.Contains("방어력") || effect.Contains("생명 보호막"))
            {
                if (BuffManager.Instance != null)
                {
                    BuffManager.Instance.AddBuff("DefenseUp", 3f, 10f);
                    Debug.Log("[ConsumableSystem] Defense increase buff added (+3 defense for 10s).");
                }
                else
                {
                    Debug.LogWarning("[ConsumableSystem] BuffManager instance not found.");
                }
                return;
            }

            // Speed boost
            if (effect.Contains("속도"))
            {
                if (BuffManager.Instance != null)
                {
                    BuffManager.Instance.AddBuff("SpeedUp", 2f, 10f);
                    Debug.Log("[ConsumableSystem] Speed increase buff added (+2 speed for 10s).");
                }
                else
                {
                    Debug.LogWarning("[ConsumableSystem] BuffManager instance not found.");
                }
                return;
            }

            // Critical chance
            if (effect.Contains("크리티컬") || effect.Contains("치명타"))
            {
                if (BuffManager.Instance != null)
                {
                    BuffManager.Instance.AddBuff("CritUp", 0.1f, 10f);
                    Debug.Log("[ConsumableSystem] Critical chance buff added (+10% crit for 10s).");
                }
                else
                {
                    Debug.LogWarning("[ConsumableSystem] BuffManager instance not found.");
                }
                return;
            }

            // Affinity / intimacy
            if (effect.Contains("친밀도") || effect.Contains("매력"))
            {
                if (BuffManager.Instance != null)
                {
                    BuffManager.Instance.AddBuff("IntimacyUp", 10f, 10f);
                    Debug.Log("[ConsumableSystem] Intimacy increase buff added (+10 affinity for 10s).");
                }
                else
                {
                    Debug.LogWarning("[ConsumableSystem] BuffManager instance not found.");
                }
                return;
            }

            // Stealth / invisibility
            if (effect.Contains("은신") || effect.Contains("시야 차단"))
            {
                // We could add a stealth buff that reduces enemy detection; placeholder.
                Debug.Log("[ConsumableSystem] Stealth/invisibility effect applied (placeholder).");
                return;
            }

            // Mana / energy recovery
            if (effect.Contains("마력 회복") || effect.Contains("에너지 보충") || effect.Contains("정신력 회복"))
            {
                // For now, just log; could add a buff that increases mana regen.
                Debug.Log("[ConsumableSystem] Mana/energy recovery effect applied (placeholder).");
                return;
            }

            // Detox
            if (effect.Contains("해독") || effect.Contains("독 제거"))
            {
                StatusInvoke("RemoveEffect", ParseStatusId("Poisoning"));   // [63-B] 중독 해제 — 구 placeholder 실체화
                Debug.Log("[ConsumableSystem] Detox effect applied.");
                return;
            }

            // Status cure
            if (effect.Contains("상태이상 방지") || effect.Contains("상태 이상"))
            {
                StatusInvoke("RemoveAllEffects");   // [63-B] 전체 상태이상 해제 — 구 placeholder 실체화
                Debug.Log("[ConsumableSystem] Status cure effect applied.");
                return;
            }

            // Default: just log
            Debug.Log($"[ConsumableSystem] Effect '{effect}' applied (no specific gameplay change).");
        }

        // ── [63-B] 상태이상 시스템 브리지 (Core.Data→Systems 참조 제약 — 리플렉션, PlayerHealth.FindSystemType 선례) ──
        private static System.Type _sesType;      // PlayerStatusEffectSystem
        private static System.Type _seIdType;     // StatusEffectId

        private static System.Type FindStatusType(string typeName)
        {
            string full = "ProjectName.Systems." + typeName;
            var t = System.Type.GetType(full);
            if (t != null) return t;
            foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                t = asm.GetType(full);
                if (t != null) return t;
                t = asm.GetType(typeName);
                if (t != null) return t;
            }
            return null;
        }

        /// <summary>[63-B] 상태이상 시스템 정적 메서드 호출 — 브리지 실패는 무음 흡수(소비 흐름 보호).</summary>
        private static void StatusInvoke(string methodName, params object[] args)
        {
            try
            {
                if (_sesType == null || _seIdType == null)
                {
                    _sesType = FindStatusType("PlayerStatusEffectSystem");
                    _seIdType = FindStatusType("StatusEffectId");
                }
                if (_sesType == null) return;
                var m = _sesType.GetMethod(methodName, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                m?.Invoke(null, args);
            }
            catch (System.Exception) { /* 브리지 실패 무음 — 소비 흐름 보호 */ }
        }

        private static object ParseStatusId(string name)
        {
            if (_seIdType == null) _seIdType = FindStatusType("StatusEffectId");
            return _seIdType != null ? System.Enum.Parse(_seIdType, name) : null;
        }

        private static void HealPlayer(float amount)
        {
            var health = PlayerHealth.Instance;
            if (health != null)
            {
                health.Heal(amount);
            }
            else
            {
                Debug.LogWarning("[ConsumableSystem] PlayerHealth instance not found.");
            }
        }
    }
}