using System.Collections.Generic;

namespace ProjectName.Core.Data
{
    /// <summary>
    /// [P6] DB 약초 id → 인벤 약초 id 번역 — 단일 진실 공급원(Core).
    /// AlchemyBenchUTK(마약 단계 경로 + 조합 80종 경로)와 CraftingHelper.CraftAlchemy(소비 id 교체)가 공용한다.
    /// 설계 근거 — GAME_DATA.md 약초 표(4속성×10종)와 PlayerInventory 인벤 약초 설명 문구를 판독해,
    /// 기능이 일치하는 쌍만 1:1로 고정했다(외형 유사성(색·이끼)보다 기능 일치 우선 —
    /// 예: 은빛 이끼는 이끼 계열 재료가 아니라 해독 기능 약초에 대응).
    /// </summary>
    public static class HerbIdTranslation
    {
        // 1:1 확정 쌍 — DB 약초(id·기능 문구) ↔ 인벤 약초(id·기능 문구).
        private static readonly Dictionary<string, string> DbHerbToInventoryHerbId = new Dictionary<string, string>
        {
            { "H1", "herb_red" },      // H1 회복꽃 "기본 치유" ↔ herb_red "빨간 약초. 기본 치료 성분."(회복성 최저단계)
            { "H6", "herb_green" },    // H6 피부재생풀 "상처 치유/재생" ↔ herb_green "초록 약초. 재생/회복 성분."
            { "A1", "herb_purple" },   // A1 쓴풀 "기본 독성 베이스" ↔ herb_purple "보라색 약초. 독성 성분."(공격성 최저단계)
            { "M2", "herb_yellow" },   // M2 환각포자 "환각 유발" ↔ herb_yellow "노란 약초. 환각/마취 성분."(정신성)
            { "H7", "herb_silver" },   // H7 해독초 "해독" ↔ herb_silver "은색 이끼. 해독 성분."
        };

        /// <summary>DB 약초 id → 인벤 약초 id 번역(일관 폴백 규칙 1개): 근거 없는 DB 약초는 같은 속성의
        /// 1:1 앵커 인벤 약초로 대응한다 — 공격성→A1(쓴풀↔독나물) / 정신성→M2(환각포자↔황혼초) /
        /// 회복성→H1(회복꽃↔치유초, 최저단계 우선) / 물리성→약초(물리성에 대응하는 인벤 색 약초가 없어,
        /// 유일한 범용 "기본 약초"가 앵커 — 잡초 "기초" 계열 대응).
        /// 속성 판독은 HerbInfo.attribute(HerbData.cs의 HerbAttribute — 공격/정신/회복/물리) 기준.
        /// DB 미등록 id는 매핑할 근거가 없으므로 null 반환 — 호출부는 null로 id를 대체하지 말고
        /// 원문 id를 유지해야 한다(무근거 임의 대응 금지).</summary>
        public static string TranslateDbHerbIdToInventoryHerbId(string dbHerbId)
        {
            if (string.IsNullOrEmpty(dbHerbId)) return null;
            if (DbHerbToInventoryHerbId.TryGetValue(dbHerbId, out string mapped)) return mapped;
            var info = HerbDatabase.GetHerbInfo(dbHerbId);
            if (string.IsNullOrEmpty(info.displayName)) return null;   // DB 미등록 id — 매핑 불가(GetHerbInfo 센티널은 displayName 빈값)
            switch (info.attribute)
            {
                case HerbAttribute.Attack: return "herb_purple";
                case HerbAttribute.Mental: return "herb_yellow";
                case HerbAttribute.Recovery: return "herb_red";
                case HerbAttribute.Physical: return "herb_yakcho";
            }
            return null;
        }

        /// <summary>[DB 약초 exact-id passthrough] 인벤 슬롯에 DB 약초 id 원문 아이템이 실존하는지 판정한다.
        /// HerbPickup이 DB id 원문으로 지급한 채집 약초를 조합·마약 제작 체인에서 번역 없이 원문으로
        /// 쓰기 위한 분기 판정 — 실존 시 호출부(AlchemyBenchUTK 조합/마약 경로, CraftingHelper 소비 id 교체)는
        /// 번역을 생략하고 원문 id를 유지한다. 슬롯 실존 판정은 인벤 슬롯 순회(GetItemCount) 기준이며,
        /// 정적 정의 조회(GetItemById)와 무관하다 — DB 약초는 정적 정의 없이 애드혹 ItemData로 지급되므로
        /// 정의 조회로는 판정할 수 없다. EditMode 무인벤 환경(PlayerInventory.Instance 미생성 또는
        /// 슬롯 미초기화)에서는 false 반환 — 호출부가 기존 번역 경로를 그대로 유지한다(기존 매핑 핀 회귀 없음).</summary>
        public static bool InventoryContainsDbHerbId(string dbHerbId)
        {
            if (string.IsNullOrEmpty(dbHerbId)) return false;
            var inventory = ProjectName.Core.PlayerInventory.Instance;
            if (inventory == null || inventory.GetAllSlots() == null) return false;   // 무인벤 — 기존 번역 경로 유지
            return inventory.HasItem(dbHerbId);
        }
    }
}
