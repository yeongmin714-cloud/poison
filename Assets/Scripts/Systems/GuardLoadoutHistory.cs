using System.Collections.Generic;
using UnityEngine;
using ProjectName.Core;

namespace ProjectName.Systems
{
    /// <summary>
    /// [249차] 병사 장비 이력 레지스트리 — 병사별 "플레이어가 지정한 착용 장비"의 세션 유지 저장소.
    /// 단일 진실원은 GuardPlaceholder의 6슬롯(HelmetItem/ArmorItem/BootsItem/GlovesItem/ShieldItem/WeaponItem)이며,
    /// 본 클래스는 리스폰 시 착용 상태를 복원하기 위한 이력 미러다(시각·상태창 UI·전리품이 모두 슬롯을 읽는다).
    /// 키: "{씬명}/{병사 GameObject명}" — 막사 수비병은 영지 리빌드마다 동일 명명(BarracksAlly_{i})으로
    /// 재생성되므로 이름 기반이 세션 내 안정 키가 된다. 게임 재시작 간 영속은 세이브 연동 확장 항목(별도).
    /// 기록 지점: GuardPlaceholder.UpdateVisual(착용/해제/시스템 장착의 공통 훅) — 슬롯 변경의 의미론적 시점.
    /// 소멸 지점: DropEquippedItems(사망 전리품 드롭 — 부활/재스폰 시 맨몸이 정합).
    /// </summary>
    public static class GuardLoadoutHistory
    {
        private static readonly Dictionary<string, PlayerInventory.ItemData[]> _history = new();

        private static string KeyOf(GuardPlaceholder g)
        {
            if (g == null || g.gameObject == null) return null;
            return $"{g.gameObject.scene.name}/{g.gameObject.name}";
        }

        /// <summary>현재 6슬롯 상태를 이력에 기록(덮어쓰기). 슬롯이 단일 진실원 — 기록은 스냅샷만 한다.</summary>
        public static void Record(GuardPlaceholder g)
        {
            string key = KeyOf(g);
            if (key == null) return;
            _history[key] = new[]
            {
                g.HelmetItem, g.ArmorItem, g.BootsItem, g.GlovesItem, g.ShieldItem, g.WeaponItem
            };
        }

        /// <summary>이력 존재 여부(키 유효성 포함).</summary>
        public static bool Has(GuardPlaceholder g)
        {
            string key = KeyOf(g);
            return key != null && _history.ContainsKey(key);
        }

        /// <summary>이력을 슬롯에 복원. 복원했으면 true — 호출측(스폰)은 랜덤 롤을 건너뛴다.</summary>
        public static bool TryApply(GuardPlaceholder g)
        {
            string key = KeyOf(g);
            if (key == null || !_history.TryGetValue(key, out var gear)) return false;
            g.HelmetItem = gear[0]; g.ArmorItem = gear[1]; g.BootsItem = gear[2];
            g.GlovesItem = gear[3]; g.ShieldItem = gear[4]; g.WeaponItem = gear[5];
            Debug.Log($"[GuardLoadoutHistory] {g.gameObject.name} 지정 장비 이력 복원 — 롤 스킵");
            return true;
        }

        /// <summary>[249차] 아군 무장비 스폰 규칙 시행 — 이력 없는 아군은 스폰 롤 장비를 벗긴다.
        /// 소속(SetRecruited) 확정 후 호출 전제(스폰 시점엔 소속 미확정이므로 스폰너가 아닌 빌더에서 시행).
        /// 벗긴 뒤 공백 상태를 이력에 기록해 이후 리스폰에서도 무장비-복원 경로가 동일하게 작동하게 한다.
        /// 비소속 병사는 무시(랜덤 롤 유지 계약).</summary>
        public static void EnforceAllyNakedSpawn(GuardPlaceholder g)
        {
            if (g == null || !g.IsAlly || Has(g)) return;
            g.HelmetItem = null; g.ArmorItem = null; g.BootsItem = null;
            g.GlovesItem = null; g.ShieldItem = null; g.WeaponItem = null;
            Record(g);   // 공백 이력 — 이후 착용 시 Record가 실제 장비로 갱신
            g.UpdateVisual();
            GuardVisualAttachSystem.RequestRefreshFor(g);
            Debug.Log($"[GuardLoadoutHistory] {g.gameObject.name} 아군 무장비 스폰 적용(이력 없음) — 롤 장비 벗김");
        }

        /// <summary>이력 소멸(사망 전리품 드롭 등) — 재스폰 시 맨몸 스폰이 정합.</summary>
        public static void Clear(GuardPlaceholder g)
        {
            string key = KeyOf(g);
            if (key != null && _history.Remove(key))
                Debug.Log($"[GuardLoadoutHistory] {g.gameObject.name} 이력 소멸(드롭) — 재스폰 시 맨몸");
        }

        // ===== [250차 P4] 세이브 연동 — JsonUtility 호환 DTO =====
        // Dictionary는 JsonUtility가 직렬화하지 못하므로 List로 평면화한다.
        // 슬롯은 PlayerInventory.ItemData 전체가 아닌 id+count 최소 필드만 담는다 —
        // rarity 등 정의 데이터는 로드 시 GetItemById 재조회로 복원(정의는 정적 필드라 인스턴스 상태가 없음).
        // count는 착용 장비 특성상 스택 개념이 없어 착용(비어있지 않음) 시 항상 1이다.

        [System.Serializable]
        private class GuardSlotSaveEntry
        {
            public string id;    // PlayerInventory.ItemData.id — 없는 슬롯은 ""
            public int count;    // 착용 시 1 고정, 빈 슬롯 0
        }

        [System.Serializable]
        private class GuardSaveEntry
        {
            public string scene;               // 키 규약 "{씬명}/{GO명}"의 씬명
            public string goName;              // 병사 GameObject명
            public GuardSlotSaveEntry[] slots; // 6슬롯 [투구/갑옷/신발/장갑/방패/무기]
        }

        [System.Serializable]
        private class GuardHistorySaveBlock
        {
            public List<GuardSaveEntry> entries = new List<GuardSaveEntry>();
        }

        /// <summary>
        /// [250차 P4] 이력 전체를 JSON으로 수출(SaveManager 세이브 저장용).
        /// 키 "{씬명}/{GO명}"은 scene/goName 필드로 분해하고, 슬롯은 id+count 최소 필드로 직렬화한다.
        /// 빈 히스토리는 "[]" — 로드 시 ImportSaveData가 무시한다.
        /// </summary>
        public static string ExportSaveData()
        {
            var entries = new List<GuardSaveEntry>();
            foreach (var kvp in _history)
            {
                if (string.IsNullOrEmpty(kvp.Key) || kvp.Value == null) continue;
                int slash = kvp.Key.IndexOf('/');
                if (slash <= 0) continue; // 키 규약 위반 — 수출 불가(정상 경로에선 발생하지 않음)
                var entry = new GuardSaveEntry
                {
                    scene = kvp.Key.Substring(0, slash),
                    goName = kvp.Key.Substring(slash + 1),
                    slots = new GuardSlotSaveEntry[6]
                };
                for (int i = 0; i < 6; i++)
                {
                    var item = i < kvp.Value.Length ? kvp.Value[i] : null;
                    entry.slots[i] = new GuardSlotSaveEntry
                    {
                        id = item != null && !string.IsNullOrEmpty(item.id) ? item.id : "",
                        count = item != null ? 1 : 0
                    };
                }
                entries.Add(entry);
            }
            if (entries.Count == 0) return "[]"; // 빈 히스토리
            return JsonUtility.ToJson(new GuardHistorySaveBlock { entries = entries });
        }

        /// <summary>
        /// [250차 P4] 수출 JSON으로 이력을 복원(SaveManager 로드용). 기존 세션 이력을 대체한다 —
        /// 다른 슬롯 재로드 시 스테일 엔트리가 남지 않게 하기 위함(로드된 세이브가 권위 상태).
        /// json null/빈(구세이브)은 무시. 슬롯 id는 GetItemById 재조회로 복원하며(rarity 등 정의 포함),
        /// 미존재 id는 빈 슬롯으로 폴백. 키 규약은 Record와 동일 "{씬명}/{GO명}".
        /// </summary>
        public static void ImportSaveData(string json)
        {
            if (string.IsNullOrEmpty(json)) return; // 구세이브(null)/빈 값 — 무시
            try
            {
                if (json == "[]") { _history.Clear(); return; } // 빈 히스토리 세이브 — 이력 소거
                var block = JsonUtility.FromJson<GuardHistorySaveBlock>(json);
                if (block == null || block.entries == null || block.entries.Count == 0) return;
                _history.Clear();
                foreach (var entry in block.entries)
                {
                    if (entry == null || string.IsNullOrEmpty(entry.scene) || string.IsNullOrEmpty(entry.goName))
                        continue;
                    var gear = new PlayerInventory.ItemData[6];
                    var slots = entry.slots;
                    for (int i = 0; i < 6; i++)
                    {
                        var slot = slots != null && i < slots.Length ? slots[i] : null;
                        if (slot != null && !string.IsNullOrEmpty(slot.id))
                            gear[i] = PlayerInventory.GetItemById(slot.id); // 미조회(null)면 빈 슬롯 폴백
                    }
                    _history[$"{entry.scene}/{entry.goName}"] = gear;
                }
                Debug.Log($"[GuardLoadoutHistory] 세이브에서 장비 이력 복원 — {block.entries.Count}명");
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[GuardLoadoutHistory] 이력 수출본 역직렬화 실패 — 무시: {ex.Message}");
            }
        }
    }
}
