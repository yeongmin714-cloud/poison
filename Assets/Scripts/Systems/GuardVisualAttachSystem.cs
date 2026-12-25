using System.Collections.Generic;
using UnityEngine;
using ProjectName.Core;
#pragma warning disable 0414

namespace ProjectName.Systems
{
    /// <summary>
    /// 2026: 병사(Soldier) 방어구 비주얼 부착 시스템 (ADDITIVE — 플레이어 ArmorVisualAttachSystem과 무관).
    ///
    /// 병사(GuardPlaceholder)의 본 릭(27 bones, Blender식 `.L/.R` 접미 이름 — spine/spine.001..005,
    /// shoulder/upper_arm/forearm/hand/breast/pelvis/thigh/shin/foot/toe)에
    /// 병사가 착용 중인 장비(GuardPlaceholder의 HelmetItem/ArmorItem/BootsItem/GlovesItem/ShieldItem/
    /// WeaponItem)의 GLB 비주얼을 부착한다.
    ///
    /// - 슬롯 판정: 아이템 id 키워드(helmet/armor/boot|shoe/glove/shield) → VisualSlot.
    ///   무기는 WeaponItem 전용 경로([P30 후속②] AddWeaponToDesired — {tier}_{kind} GLB: steel_sword 등).
    /// - 부착 본 매핑: 크라운=spine.005, 가슴=spine.003, 척추=spine, 손/발=hand.L/.R·foot.L/.R,
    ///   방패=hand.L(폴백 forearm.L). `.L/.R` 접미 그대로 정확 매칭 → 대소문자 무시 → 부분일치 순.
    /// - GLB 없는 절차 장비(equip_armor_*)는 티어 기본 비주얼(steel/wood)로 폴백해 병사가 항상 방어구를 입게 한다.
    ///   (덩치 1.8x 병사는 모델 부모 스케일이 그대로 본에 전파 — 본 공간 스케일 1.0이면 자동 확대.)
    /// - 딩글톤: Instance + Ensure(parent). 임의 구독 없음 (폴링 동기화).
    /// </summary>
    public class GuardVisualAttachSystem : MonoBehaviour
    {
        const string LogTag = "[GuardVisual]";
        const string GlbResourceRoot = "Models/UserProvided/";
        const float SyncIntervalSec = 0.35f;

        /// <summary>병사 비주얼 슬롯 (아이템 id 키워드로 판정).</summary>
        public enum VisualSlot
        {
            None,       // 비주얼 없음 (재료/기타)
            Helmet,
            Armor,
            Shoes,
            Gloves,
            Back,
            Weapon,     // [P30 후속②] 무기 — WeaponItem 전용(GLB {tier}_{kind}: steel_sword 등)
        }

        /// <summary>부착 상태 — 비주얼 리스트 + 부착한 itemId.</summary>
        class SlotState
        {
            public string itemId;
            public readonly List<GameObject> visuals = new List<GameObject>();
        }

        // ===== 싱글톤 =====
        public static GuardVisualAttachSystem Instance { get; private set; }

        // ===== 상태 =====
        readonly Dictionary<int, Dictionary<VisualSlot, SlotState>> _perGuard =
            new Dictionary<int, Dictionary<VisualSlot, SlotState>>();
        float _syncTimer;

        // [256차 P-B] 포즈 독립 피팅 — 비-idle(공격/피격 애니) 포즈에서 계산된 스냅을 즉시 봉인하지 않고
        //   유예 큐에 보관 → Update 폴링에서 idle(기준 포즈) 도달 시 재피팅(FitBodyGearPositionCore 재진입).
        //   근원: bone.position은 그 순간 포즈의 세계 좌표 → 스냅이 부모 본 localOffset에 포즈 오차를 봉인(벗어남 결함).
        class PendingFit
        {
            public GameObject visual;
            public GameObject body;
            public Transform bone;
            public VisualSlot slot;
            public float queuedAt;
        }
        readonly List<PendingFit> _pendingFits = new List<PendingFit>();
        const float FitGraceSeconds = 2f;   // [256차 P-B] 유예 상한 — 초과 시 비-idle이라도 강제 피팅(무한 미피팅 방지)

        // ===== 병사 본 맵 (슬롯별 후보 본 이름 — .L/.R 접미 그대로. 순서: 정확 매칭 사전순 우선) =====
        static readonly Dictionary<VisualSlot, string[]> SoldierBoneMap = new Dictionary<VisualSlot, string[]>
        {
            // 크라운(헬멧) → spine.005 (폴백 spine)
            { VisualSlot.Helmet,  new[] { "spine.005", "spine.003", "spine" } },
            // 가슴/등(갑옷) → spine.003 (폴백 spine)
            { VisualSlot.Armor,   new[] { "spine.003", "spine.005", "spine" } },
            // 양발
            { VisualSlot.Shoes,   new[] { "foot.L", "foot.R" } },
            // 양손
            { VisualSlot.Gloves,  new[] { "hand.L", "hand.R" } },
            // 방패 → 왼손 (폴백 왼팔)
            { VisualSlot.Back,    new[] { "hand.L", "forearm.L" } },
            // [P30 후속②] 무기 → 오른손 (폴백 오른팔/왼손). 활만 왼손 우선(AttachVisuals에서 재정렬)
            { VisualSlot.Weapon,  new[] { "hand.R", "forearm.R", "hand.L" } },
        };

        // [P30 후속②] 활(양손) 부착 본 — 왼손 우선(활쏘기 자세, 플레이어 WeaponEquipManager 규약 동일)
        static readonly string[] BowBoneCandidates = { "hand.L", "forearm.L", "hand.R" };

        // [P30 후속②] 무기 GLB 티어 폴백 순서 (id에서 티어 미확정/미존재 시 — Models/UserProvided/{tier}_{kind}.glb)
        // steel 우선: 레거시 병사 전리품(iron_sword 등)이 에픽(crystal)으로 과장되지 않게.
        static readonly string[] WeaponTierFallbacks = { "steel", "stone", "wood", "crystal" };

        // 티어 기본 폴백 (GLB 없는 절차 장비용)
        static string TierFallback(VisualSlot slot, int level)
            => slot == VisualSlot.Helmet ? (level >= 40 ? "steel_helmet" : (level >= 20 ? "wood_helmet" : null))
             : slot == VisualSlot.Armor  ? (level >= 40 ? "steel_armor"  : (level >= 20 ? "wood_armor"  : null))
             : null;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>부모 GO에 컴포넌트 추가 (이미 있으면 스킵). 부트/테스트 씬에서 1회 호출.</summary>
        public static void Ensure(GameObject parent)
        {
            if (parent == null || parent.GetComponent<GuardVisualAttachSystem>() != null) return;
            parent.AddComponent<GuardVisualAttachSystem>();
        }

        /// <summary>
        /// [P30 후속②] 즉시 동기화 트리거 — 장비 등록(EquipAllyItem) 등 슬롯 변경 직후 호출.
        /// 0.35s 폴링 대기 없이 해당 병사 rig을 즉시 재부착. 인스턴스 부재 시 자동 Ensure(셀프 힐링) 후 동기화.
        /// 멱등 — 중복 호출해도 upToDate 판정으로 재부착 스킵.
        /// </summary>
        public static void RequestRefreshFor(GuardPlaceholder guard)
        {
            if (guard == null) return;
            var inst = Instance;
            if (inst == null)
            {
                inst = Object.FindAnyObjectByType<GuardVisualAttachSystem>(FindObjectsInactive.Include);
                if (inst == null)
                {
                    var go = new GameObject("GuardVisualAttachSystem");
                    inst = go.AddComponent<GuardVisualAttachSystem>();
                    Debug.Log($"{LogTag} 인스턴스 부재 — 자동 생성(Ensure) 후 즉시 동기화");
                }
            }
            try
            {
                inst.SyncGuard(guard);
                inst._syncTimer = 0f;   // 다음 폴링 주기 정상화
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"{LogTag} RequestRefreshFor 예외: {e.Message}");
            }
        }

        // ===== 폴링 동기화 (0.35s 스로틀) =====
        private void Update()
        {
            _syncTimer += Time.deltaTime;
            if (_syncTimer < SyncIntervalSec) return;
            _syncTimer = 0f;

            var guards = Object.FindObjectsByType<GuardPlaceholder>(FindObjectsInactive.Exclude);
            foreach (var g in guards)
            {
                if (g == null) continue;
                try { SyncGuard(g); }
                catch (System.Exception e) { Debug.LogWarning($"{LogTag} SyncGuard 예외: {e.Message}"); }
            }

            // [256차 P-B] 유예 큐 소화 — idle(기준 포즈) 도달한 병사만 재피팅, 유예 초과분은 강제 피팅
            ProcessPendingFits();
        }

        // ===== 슬롯 판정 =====
        public static VisualSlot VisualSlotFor(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return VisualSlot.None;
            string id = itemId.ToLowerInvariant();
            if (id.Contains("helmet")) return VisualSlot.Helmet;
            if (id.Contains("armor")) return VisualSlot.Armor;
            if (id.Contains("boot") || id.Contains("shoe")) return VisualSlot.Shoes;
            if (id.Contains("glove")) return VisualSlot.Gloves;
            if (id.Contains("shield")) return VisualSlot.Back;
            return VisualSlot.None;
        }

        // ===== 대상 동기화 =====
        void SyncGuard(GuardPlaceholder guard)
        {
            int key = guard.GetHashCode();
            var body = ResolveBody(guard);
            if (body == null) return;

            // [후속22] GuardPlaceholder 장비 필드(실착 플레이어 방어구)를 시각 슬롯 맵으로.
            // 전리품(DropEquippedItems)도 동일 필드 소스이므로 "보이는 그대로 드랍"된다.
            // (기존 GuardEquipmentSystem.GetAllGuardEquipment 의존은 제거 — 무기/악기 비주얼은 별도 시스템)
            var desired = new Dictionary<VisualSlot, string>();
            AddFieldToDesired(guard, guard.HelmetItem, desired);
            AddFieldToDesired(guard, guard.ArmorItem, desired);
            AddFieldToDesired(guard, guard.BootsItem, desired);
            AddFieldToDesired(guard, guard.GlovesItem, desired);
            AddFieldToDesired(guard, guard.ShieldItem, desired);
            AddWeaponToDesired(guard.WeaponItem, desired);   // [P30 후속②] 무기 비주얼 — 폴링 누락분 보완

            if (!_perGuard.TryGetValue(key, out var slots))
                _perGuard[key] = slots = new Dictionary<VisualSlot, SlotState>();

            // ① 원하는 슬롯 부족/불일치 → 재부착
            foreach (var kv in desired)
            {
                // [256차 P-B] 선심 — 재부착 판정 사유 국소화. itemId 기준 비교 확인(내구도 등 상태 변화는 슬롯 변화 아님):
                //   판정은 itemId 불일치 / 신규 / 비주얼 소멸 3가지뿐 — 피격(생존) 시 본 경로 발화 여부를 다음 Play에서 판독.
                bool hasState = slots.TryGetValue(kv.Key, out var st);
                string why;
                if (!hasState) why = "신규(상태없음)";
                else if (st.itemId != kv.Value) why = $"itemId불일치({st.itemId}→{kv.Value})";
                else if (!AllAlive(st.visuals)) why = "비주얼소멸(AllAlive=false)";
                else continue;
                Debug.Log($"[256차][GES] 재부착판정 guard={guard.name} slot={kv.Key} itemId={kv.Value} 이유={why}");
                DestroySlot(slots, kv.Key, guard.name, "재부착");
                AttachVisuals(body, kv.Key, kv.Value, slots);
            }

            // ② 더 이상 원하지 않는 슬롯 → 파괴
            var stale = new List<VisualSlot>();
            foreach (var vs in slots.Keys)
                if (!desired.ContainsKey(vs)) stale.Add(vs);
            foreach (var vs in stale) DestroySlot(slots, vs, guard.name, "미요청슬롯");
        }

        /// <summary>[후속22] GuardPlaceholder 장비 필드 1개를 desired 시각 슬롯 맵에 반영 (null/무관 슬롯 무시).</summary>
        void AddFieldToDesired(GuardPlaceholder guard, PlayerInventory.ItemData field,
                               Dictionary<VisualSlot, string> desired)
        {
            if (field == null) return;
            string raw = field.id;
            if (string.IsNullOrEmpty(raw)) return;
            var vs = VisualSlotFor(raw);
            if (vs == VisualSlot.None) return;
            string resolved = ResolveVisualId(guard, vs, raw);
            if (resolved != null) desired[vs] = resolved;
        }

        /// <summary>[P30 후속②] WeaponItem 1개를 desired 시각 슬롯 맵에 반영 (id→GLB {tier}_{kind} 해석, 부재 시 슬롯 미부착).</summary>
        void AddWeaponToDesired(PlayerInventory.ItemData field,
                                Dictionary<VisualSlot, string> desired)
        {
            if (field == null) return;
            string raw = field.id;
            if (string.IsNullOrEmpty(raw)) return;
            string resolved = ResolveWeaponVisualId(raw);
            if (resolved != null) desired[VisualSlot.Weapon] = resolved;
        }

        /// <summary>
        /// [P30 후속②] 무기 id → GLB 비주얼 id 해석.
        /// 1) 원본 id 그대로, 2) {tier}_{kind} 후보(티어 추출 → crystal/steel/stone/wood 폴백).
        /// kind(sword/spear/bow/dagger) 미확정 또는 GLB 전무 → null (무기 비주얼 스킵, 데이터는 유지).
        /// </summary>
        static string ResolveWeaponVisualId(string rawId)
        {
            string kind = WeaponKind(rawId);
            if (kind == null) return null;
            if (LoadVisualPrefab(rawId) != null) return rawId;

            string tier = WeaponTier(rawId);
            if (tier != null && LoadVisualPrefab(tier + "_" + kind) != null) return tier + "_" + kind;
            foreach (var fb in WeaponTierFallbacks)
                if (fb != tier && LoadVisualPrefab(fb + "_" + kind) != null) return fb + "_" + kind;
            return null;
        }

        /// <summary>무기 id에서 종류 추출 (sword/spear/bow/dagger 키워드 — 서로 접두 충돌 없음). 미확정 null.</summary>
        static string WeaponKind(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            string low = id.ToLowerInvariant();
            if (low.Contains("sword"))  return "sword";
            if (low.Contains("spear"))  return "spear";
            if (low.Contains("bow"))    return "bow";
            if (low.Contains("dagger")) return "dagger";
            return null;
        }

        /// <summary>무기 id에서 티어 추출 (마지막 '_' 토큰이 GLB 티어면 반환 — weapon_sword_steel/steel_sword 공용). 미확정 null.</summary>
        static string WeaponTier(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            int idx = id.LastIndexOf('_');
            if (idx < 0 || idx == id.Length - 1) return null;
            string tail = id.Substring(idx + 1).ToLowerInvariant();
            foreach (var t in WeaponTierFallbacks)
                if (tail == t) return t;
            return null;
        }

        static bool AllAlive(List<GameObject> list)
        {
            if (list == null || list.Count == 0) return false;
            foreach (var v in list) if (v == null) return false;
            return true;
        }

        void AttachVisuals(GameObject body, VisualSlot slot, string itemId,
                           Dictionary<VisualSlot, SlotState> slots)
        {
            if (!slots.TryGetValue(slot, out var st))
                slots[slot] = st = new SlotState();
            st.itemId = itemId;

            // [P30 후속②] 활(양손)은 왼손 우선 — 그 외 무기/방어구는 슬롯 기본 본 순서
            var boneNames = SoldierBoneMap[slot];
            if (slot == VisualSlot.Weapon && itemId.Contains("bow"))
                boneNames = BowBoneCandidates;

            // [624차] 슬롯 부착 정책 — Shoes/Gloves만 좌우(.L/.R) 쌍 부착, 나머지 단일 슬롯은
            //   후보 배열의 폴백 순서 의미로 첫 성공 본 1개에만 부착. 기존 무break 순회는 후보 본
            //   전부에 중첩 Instantiate되어(probe622 실측: 병사당 Helmet×3·Armor×3·Weapon×3·Back×2)
            //   "장비가 너무 많이 겹친다" 체감의 근원 — 단일 슬롯은 break로 중첩 해소.
            bool sidedSlot = slot == VisualSlot.Shoes || slot == VisualSlot.Gloves;

            foreach (var boneName in boneNames)
            {
                var bone = FindBoneOnTarget(body, new[] { boneName });
                if (bone == null) continue;

                // [후속22] Shoes/Gloves는 좌우 본(.L/.R)에 {id}_left / {id}_right GLB 부착 (부재 시 원본 {id} 폴백)
                string visualId = ResolveSideVisualId(slot, boneName, itemId);
                var prefab = LoadVisualPrefab(visualId);
                if (prefab == null) continue;

                var visual = Object.Instantiate(prefab, bone);
                visual.name = visualId;
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localScale = Vector3.one; // 본 공간 — 덩치 1.8x는 부모 스케일이 자동 전파
                // [201차] 손에 쥐는 슬롯(무기/방패)은 병사 신장 비율로 월드 크기 정규화 —
                //   GLB 자연 크기 편차·덩치 차이와 무관하게 "병사 크기에 맞춘" 부착(사용자 요구).
                //   신체 착용 슬롯(Helmet/Armor/Shoes/Gloves)은 부모 스케일 자동 전파 유지(본 핏 보존).
                if (slot == VisualSlot.Weapon || slot == VisualSlot.Back)
                    NormalizeHandItemScale(visual, body, visualId);
                // [218차] 신체 착용 슬롯(Helmet/Armor/Shoes/Gloves)도 병사 신장 비율 정규화 적용 —
                //   위 201차 주석의 "신체 슬롯은 부모 스케일 전파 유지(무정규화)" 방침을 폐지한 것(Weapon/Back
                //   경로 2줄 자체는 무손상). AVAS _targetSize 원값 환산 배수 사용 — 아래 BodyGearSizeRatio 주석 참조.
                if (slot == VisualSlot.Helmet || slot == VisualSlot.Armor
                    || slot == VisualSlot.Shoes || slot == VisualSlot.Gloves)
                    NormalizeBodyGearScale(visual, body, slot);
                // [218차] 위치 피팅(앵커 스냅+덩치 재중심화) — 위 크기 정규화 후 단계. 비신체 슬롯은 내부 무동작.
                FitBodyGearPosition(visual, bone, body, slot);
                st.visuals.Add(visual);
                // [256차 P-B] 선심 — 실제 GLB 인스턴스 생성 지점(InstantiateVisual 상당). 부착 이력 상시 판독용.
                Debug.Log($"[256차][GES] 부착 guard={body.name} slot={slot} itemId={visualId} 이유=Instantiate({boneName})");

                // [무번호 26-ST3] 병사 스윙 휘적 리본 부착 — 무기 GLB 인스턴스 자식으로 팁 트레일(플레이어 WeaponSwingTrail과 별개 인스턴스)
                // 슬롯 판정(실측): 병사 무기는 VisualSlot.Weapon으로만 해석(ResolveWeaponVisualId → desired[VisualSlot.Weapon]) —
                // Shoes/Gloves(.L/.R 사이드 GLB) 등 비무기 슬롯에는 부착하지 않는다. try/catch는 GuardPlaceholder 선례 준용.
                if (slot == VisualSlot.Weapon)
                {
                    try { SoldierSwingTrail.AttachTo(visual); } catch (System.Exception) { }
                }

                if (!sidedSlot) break;   // [624차] 단일 슬롯은 첫 성공 본 1개만 부착(좌우 쌍 슬롯만 전체 순회)
            }
        }

        // ────── [201차] 손에 쥐는 장비 신장 비율 정규화 ──────

        /// <summary>무기 kind별 목표 길이(병사 신장 배수) — 검 0.70·창 0.95·활 0.75·단검 0.40. 미확정(kind 없음) 0.70.</summary>
        internal static float WeaponLengthRatio(string visualId)
        {
            if (string.IsNullOrEmpty(visualId)) return 0.70f;
            string low = visualId.ToLowerInvariant();
            if (low.Contains("spear"))  return 0.95f;
            if (low.Contains("bow"))    return 0.75f;
            if (low.Contains("dagger")) return 0.40f;
            return 0.70f;   // sword 및 기타
        }

        /// <summary>방패(Back 슬롯 — hand.L 부착) 목표 최대폭(병사 신장 배수).</summary>
        internal const float ShieldWidthRatio = 0.40f;

        /// <summary>
        /// 병사 신장(body 렌더러 bounds 높이) 대비 목표 최대축으로 균일 스케일 보정 1회.
        /// GLB를 부착 직후 실측 bounds로 보정 — 본 공간 localScale=one 유지(부모 전파와 합산되지 않게 명시 배수로 재조정).
        /// bounds 무효(0)면 무동작 — 파손 방지.
        /// </summary>
        void NormalizeHandItemScale(GameObject visual, GameObject body, string visualId)
        {
            float guardH = MeasureGuardHeight(body);
            if (guardH <= 0.01f) return;

            var rends = visual.GetComponentsInChildren<Renderer>();
            float curMax = 0f;
            foreach (var r in rends)
            {
                if (r == null || r.bounds.size == Vector3.zero) continue;
                curMax = Mathf.Max(curMax, Mathf.Max(r.bounds.size.x, Mathf.Max(r.bounds.size.y, r.bounds.size.z)));
            }
            if (curMax <= 0.001f) return;

            float ratio = (visualId != null && visualId.Contains("shield")) ? ShieldWidthRatio : WeaponLengthRatio(visualId);
            float desired = guardH * ratio;
            visual.transform.localScale *= desired / curMax;
        }

        /// <summary>병사 신장 — 전 렌더러 world bounds 높이(캡슐/레챗 등 절차 폴백 포함).</summary>
        static float MeasureGuardHeight(GameObject body)
        {
            if (body == null) return 0f;
            var rends = body.GetComponentsInChildren<Renderer>();
            bool any = false;
            var b = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var r in rends)
            {
                if (r == null) continue;
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            return any ? b.size.y : 0f;
        }

        // ────── [218차] 신체 착용 장비(투구/갑옷/신발/장갑) 신장 비율 정규화 — AVAS 기법 이식 ──────

        // [218차] 슬롯별 목표 최대 치수의 "병사 신장 배수" — AVAS(ArmorVisualAttachSystem) _targetSize 원값 환산.
        //   유도식: AVAS 목표치 = 원값 × BodyScale, BodyScale = TerritoryBuilder.SoldierTargetHeight(1.8m) / NaturalBodyHeight(1.16m).
        //   병사 신장 H 기준 목표 = 원값 × (1.8/1.16) = (원값 / 1.16) × H  →  배수 = AVAS 원값 / NaturalBodyHeight(1.16).
        //   즉 1.16m 자연 신장 기준 비율(원값)을 신장 배수로 그대로 환산 — 플레이어(AVAS)와 병사(GVS) 착용 비율 등비 일치.
        //   원값 출처: ArmorVisualAttachSystem.cs _targetSize — Helmet 0.34 / Armor 0.62 / Shoes 0.36 / Gloves 0.24.
        //   ※ AVAS의 HelmetSizeTrim(×1.25)은 플레이어 경로 전용 트림 — 병사 경로는 원값 유지(미이식).
        internal const float HelmetBodySizeRatio = 0.34f / 1.16f;   // ≈0.2931
        internal const float ArmorBodySizeRatio  = 0.62f / 1.16f;   // ≈0.5345
        internal const float ShoesBodySizeRatio  = 0.36f / 1.16f;   // ≈0.3103
        internal const float GlovesBodySizeRatio = 0.24f / 1.16f;   // ≈0.2069

        /// <summary>[218차] 신체 슬롯 → 신장 배수. 정규화 대상 외 슬롯은 0(무동작 신호).</summary>
        internal static float BodyGearSizeRatio(VisualSlot slot)
        {
            switch (slot)
            {
                case VisualSlot.Helmet: return HelmetBodySizeRatio;
                case VisualSlot.Armor:  return ArmorBodySizeRatio;
                case VisualSlot.Shoes:  return ShoesBodySizeRatio;
                case VisualSlot.Gloves: return GlovesBodySizeRatio;
                default: return 0f;
            }
        }

        /// <summary>
        /// [218차] 신체 착용 슬롯 정규화 — AVAS NormalizeVisualScale 선례 포트.
        /// 비주얼 전 렌더러 bounds 최장축을 (병사 신장 × 슬롯 배수)로 균일 스케일 1회.
        /// 보정 계수 Clamp 0.12~5.0(AVAS 동일), bounds 무효(최장축 < 0.01)·신장 측정 실패는 무동작 — 파손 방지.
        /// localScale 곱셈(본 공간 one 기준 재배수 — 부모 스케일 전파와 합산되지 않게 명시 배수).
        /// </summary>
        void NormalizeBodyGearScale(GameObject visual, GameObject body, VisualSlot slot)
        {
            float guardH = MeasureGuardHeight(body);
            if (guardH <= 0.01f) return;
            float ratio = BodyGearSizeRatio(slot);
            if (ratio <= 0f) return;

            var rends = visual.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) return;
            var b = rends[0].bounds;
            foreach (var r in rends)
                if (r != null && r.enabled) b.Encapsulate(r.bounds);
            float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (maxDim < 0.01f) return;

            float scale = Mathf.Clamp(guardH * ratio / maxDim, 0.12f, 5f);
            visual.transform.localScale *= scale;
        }

        // ────── [218차] 신체 착용 장비 위치 피팅(앵커 스냅+덩치 재중심화) — AVAS 기법 이식 ──────

        // [218차] 슬롯별 위치 앵커의 "병사 신장 배수" — AVAS(ArmorVisualAttachSystem) 105차 월드 앵커 원값 환산.
        //   유도식: AVAS 앵커 오프셋 = 원값(m, 자연 신장 1.16m 기준) × BodyScale = 원값 × (1.8/1.16)
        //         = (원값 / 1.16) × 병사 신장 H  →  배수 = AVAS 원값 / NaturalBodyHeight(1.16).
        //   (218차 크기 정규화 BodyGearSizeRatio와 동일 유도식 — 플레이어(AVAS)·병사(GVS) 착용 위치 비율 등비 일치.)
        //   원값 출처: ArmorVisualAttachSystem.cs AttachVisuals 월드 앵커 —
        //     Helmet 본+0.26×BodyScale(Center) / Armor 본+0.15·전방+0.10×BodyScale /
        //     Gloves 본-0.02×BodyScale / Shoes 본-0.05×BodyScale(Bottom 접지).
        internal const float HelmetAnchorUpRatio   = 0.26f / 1.16f;   // ≈0.2241 — 투구 중심 = 크라운 본 + 상향
        internal const float ArmorAnchorUpRatio    = 0.15f / 1.16f;   // ≈0.1293 — 갑옷 중심 = 가슴 본 + 상향
        internal const float ArmorAnchorFwdRatio   = 0.10f / 1.16f;   // ≈0.0862 — 갑옷 전방 당깨기(캐릭터 전방)
        internal const float GlovesAnchorDownRatio = 0.02f / 1.16f;   // ≈0.0172 — 장갑 중심 = 손 본 - 하향
        internal const float ShoesAnchorDownRatio  = 0.05f / 1.16f;   // ≈0.0431 — 신발 바닥 = 발 본 - 하향(접지)

        /// <summary>[218차] 신체 슬롯 Bottom 접지 앵커 여부 — AVAS GetBottomAnchor 선례(:856): Shoes만 Bottom, Helmet 등 나머지 Center.</summary>
        static bool BodyGearUsesBottomAnchor(VisualSlot slot) => slot == VisualSlot.Shoes;

        /// <summary>
        /// [218차] 신체 착용 슬롯 위치 피팅 — AVAS 앵커 스냅(SnapVisualToBone :997) + 렌더 덩치 재중심화(:756) 포트.
        /// 비주얼 bounds의 대조점(Shoes=최하단 중심 Bottom / 나머지=중심 Center)을 슬롯별 앵커 월드점(본 ± 신장 배수)으로 이동.
        /// Armor는 캐릭터 전방(AVAS pFwd 선례 — body.transform.forward)으로 당깨기. 변환은 AVAS 패턴 준용(월드 델타 이동
        /// → 부모 본 localPosition에 반영). 스냅 후 [무번호 29-P13] 선례와 동일하게 렌더 덩치(정점 중앙값) 중심 보정.
        /// 본/bounds/신장 측정 실패 시 무동작(부착 자체는 유지 — 201·218차 선례). Weapon/Back은 비대상 무동작.
        /// [256차 P-B] 포즈 독립 게이트 — 진입부(시그니처 유지). 게이트·스냅·재중심화는 FitBodyGearPositionCore가 담당:
        ///   bone.position은 그 순간 포즈의 세계 좌표이므로, 비-idle(공격/피격 애니) 포즈에서 스냅하면 그 포즈 오차가
        ///   부모 본 localOffset으로 봉인되어 이후 idle에서 벗어남(사용자 실측 "공격 이후 벗어남" 결함의 근원).
        ///   따라서 비-idle 포즈에서는 봉인하지 않고 유예 큐에 적재 → Update 폴링에서 idle 도달 시 재호출(재피팅).
        ///   리그 부재(절차 폴백 바디)는 포즈 편차 없음으로 간주해 즉시 피팅(무한 유예 방지: FitGraceSeconds 상한).
        /// </summary>
        void FitBodyGearPosition(GameObject visual, Transform bone, GameObject body, VisualSlot slot)
            => FitBodyGearPositionCore(visual, bone, body, slot, forceFit: false);   // [256차 P-B] 게이트는 Core에서

        void FitBodyGearPositionCore(GameObject visual, Transform bone, GameObject body, VisualSlot slot, bool forceFit)
        {
            if (visual == null || bone == null || body == null) return;
            float guardH = MeasureGuardHeight(body);
            if (guardH <= 0.01f) return;

            // [218차] AVAS internal 헬퍼 직접 호출(동일 어셈블리 ProjectName.Systems — 접근성 조정 불필요)
            var abOpt = ArmorVisualAttachSystem.AggregateVisualBounds(visual);
            if (abOpt == null) return;
            Bounds b = abOpt.Value;
            if (b.size.x < 0.001f && b.size.y < 0.001f && b.size.z < 0.001f) return;

            // 앵커 월드점 = 본 ± (신장 배수 × 병사 신장) — AVAS 원값×BodyScale과 동값(위 유도식)
            Vector3 desired;
            switch (slot)
            {
                case VisualSlot.Helmet:
                    desired = bone.position + Vector3.up * (HelmetAnchorUpRatio * guardH);   // Center(본+상향) — AVAS :720
                    break;
                case VisualSlot.Armor:
                    desired = bone.position + Vector3.up * (ArmorAnchorUpRatio * guardH)
                                              + body.transform.forward * (ArmorAnchorFwdRatio * guardH);   // 가슴(상향+전방) — AVAS :728
                    break;
                case VisualSlot.Gloves:
                    desired = bone.position - Vector3.up * (GlovesAnchorDownRatio * guardH); // 손 본-하향 — AVAS :734
                    break;
                case VisualSlot.Shoes:
                    desired = bone.position - Vector3.up * (ShoesAnchorDownRatio * guardH);  // 발 본-하향 접지 — AVAS :750
                    break;
                default:
                    return;   // Weapon/Back 등 비대상 — 무동작(201차 경로 무손상)
            }

            // [256차 P-B] 포즈 게이트 — 기준(idle) 포즈가 아니면 스냅을 봉인하지 않고 유예 큐 적재(idle 도달 시 재피팅).
            //   강제 피팅(forceFit=true)은 유예 큐 재진입 경로 전용 — 게이트를 통과한 스냅만 오프셋에 봉인됨.
            if (!forceFit && !IsReferencePose(body, out var poseState))
            {
                EnqueuePendingFit(new PendingFit { visual = visual, body = body, bone = bone, slot = slot, queuedAt = Time.time });
                Debug.Log($"[256차][GES] Fit유예 guard={body.name} slot={slot} itemId={visual.name} 이유=비기준포즈({poseState}) — idle 도달 시 재피팅");
                return;
            }

            // 스냅 — AVAS SnapVisualToBone(:997) 동일 기하: 앵커 모드별 대조점을 desired로 이동
            Vector3 anchorPoint = BodyGearUsesBottomAnchor(slot)
                ? new Vector3(b.center.x, b.min.y, b.center.z)   // 최하단 중심 — 부츠는 발에 "신는" 배치
                : b.center;                                      // 중심 — 투구/갑옷/장갑
            visual.transform.position += desired - anchorPoint;

            // [218차] 덩치 재중심화 — AVAS :756-764([무번호 29-P13]) 포트: 스냅 후 bounds 재계산 →
            //   bounds 중심(스냅 배치 기준)과 렌더 덩치 중앙값 중심의 차이만큼 이동 — 머리/몸통 뭉치가 앵커에 안착.
            if (ArmorVisualAttachSystem.TryMeasureVisualBulk(visual, out var bulkC, out _)
                && ArmorVisualAttachSystem.AggregateVisualBounds(visual) is Bounds ab2)
            {
                Vector3 shift = ab2.center - bulkC;
                if (shift.sqrMagnitude > 0.000001f)
                    visual.transform.position += shift;
            }
        }

        // ────── [256차 P-B] 포즈 독립 피팅 — 기준 포즈 판정 + 유예 큐 ──────

        /// <summary>
        /// [256차 P-B] 기준 포즈 판정 — RigAnimationController의 현재 상태가 Idle(정지 호흡)일 때만 true.
        ///   본 기준점과 앵커 배수는 [218차] 상수(신장 배수)이므로, 기준 포즈에서의 bone.position 스냅만이
        ///   부모 본 localOffset에 포즈 오차 없이 봉인된다. 리그 부재(절차 폴백 바디/테스트)는 포즈 편차
        ///   없음으로 간주 — 즉시 피팅(레거시 경로와 동일 동작 보장).
        /// </summary>
        static bool IsReferencePose(GameObject body, out string poseState)
        {
            var rig = body != null ? body.GetComponentInParent<RigAnimationController>() : null;
            if (rig == null) { poseState = "리그부재(절차바디)"; return true; }
            var st = rig.CurrentState;
            poseState = st.ToString();
            return st == AnimationState.Idle;
        }

        /// <summary>[256차 P-B] 유예 적재 — 동일 비주얼 중복 적재 방지(멱등). 비주얼마다 최대 1항목.</summary>
        void EnqueuePendingFit(PendingFit p)
        {
            for (int i = 0; i < _pendingFits.Count; i++)
                if (_pendingFits[i].visual == p.visual) return;
            _pendingFits.Add(p);
        }

        /// <summary>
        /// [256차 P-B] 유예 큐 소화(Update 폴링 호출) — idle(기준 포즈) 도달 시 FitBodyGearPositionCore 재진입
        ///   (재호출 시점의 idle bone.position으로 재계산 → 포즈 오차 없이 봉인). 유예 상한(FitGraceSeconds) 초과분은
        ///   강제 피팅 — 무한 미피팅(영원히 걷기/전투 중인 병사의 장비 공백) 방지 폴백. 항목 소멸(비주얼/본 파괴)은 조용히 폐기.
        /// </summary>
        void ProcessPendingFits()
        {
            for (int i = _pendingFits.Count - 1; i >= 0; i--)
            {
                var p = _pendingFits[i];
                if (p.visual == null || p.bone == null || p.body == null) { _pendingFits.RemoveAt(i); continue; }
                bool idle = IsReferencePose(p.body, out var poseState);
                bool expired = Time.time - p.queuedAt >= FitGraceSeconds;
                if (!idle && !expired) continue;
                _pendingFits.RemoveAt(i);
                Debug.Log($"[256차][GES] Fit재개 guard={p.body.name} slot={p.slot} itemId={p.visual.name} 이유={(idle ? $"기준포즈({poseState})" : "유예초과")}");
                FitBodyGearPositionCore(p.visual, p.bone, p.body, p.slot, forceFit: true);
            }
        }

        /// <summary>
        /// [후속22] 슬롯/본 이름에 따라 부착할 GLB id를 결정.
        /// Shoes/Gloves는 좌우 본(foot.L/.R·hand.L/.R)에 대해 {id}_left / {id}_right GLB를 우선 사용.
        /// 좌우 전용 GLB가 없으면(또는 그 외 슬롯) 원본 {id} 그대로.
        /// </summary>
        static string ResolveSideVisualId(VisualSlot slot, string boneName, string itemId)
        {
            bool isSided = (slot == VisualSlot.Shoes || slot == VisualSlot.Gloves);
            if (!isSided || string.IsNullOrEmpty(itemId))
                return itemId;

            if (boneName.EndsWith(".R") || boneName.EndsWith(".L"))
            {
                string side = boneName.EndsWith(".L") ? "_left" : "_right";
                string sided = itemId + side;
                if (LoadVisualPrefab(sided) != null) return sided;
            }
            return itemId; // 좌우 전용 GLB 부재 → 원본 id 폴백
        }

        /// <summary>[256차 P-B] 슬롯 파괴 — 선심 로그 추가(guard 명칭 수신, 파괴 이유 표기). 로직 무변경.</summary>
        void DestroySlot(Dictionary<VisualSlot, SlotState> slots, VisualSlot slot, string guardName, string reason)
        {
            if (!slots.TryGetValue(slot, out var st)) return;
            Debug.Log($"[256차][GES] 파괴 guard={guardName} slot={slot} itemId={st.itemId} 이유={reason}");
            foreach (var v in st.visuals)
                if (v != null) Destroy(v);
            st.visuals.Clear();
            slots.Remove(slot);
        }

        // ===== GLB / 티어 폴백 =====
        static GameObject LoadVisualPrefab(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            return Resources.Load<GameObject>(GlbResourceRoot + itemId)
                   ?? Resources.Load<GameObject>(GlbResourceRoot + itemId + ".glb");
        }

        /// <summary>정확 GLB 있으면 그 id, 없으면 티어 기본 폴백 id 반환 (Helmet/Armor만).</summary>
        string ResolveVisualId(GuardPlaceholder guard, VisualSlot slot, string rawId)
        {
            if (LoadVisualPrefab(rawId) != null) return rawId;
            if (slot == VisualSlot.Helmet || slot == VisualSlot.Armor)
            {
                string fb = TierFallback(slot, guard.Level);
                if (fb != null && LoadVisualPrefab(fb) != null) return fb;
            }
            return null;
        }

        // ===== 본/바디 해석 =====
        /// <summary>병사 GO에서 릭(리그) 바디 GO를 찾는다. self/직접자식 'Body'|'GuardModel', 없으면 Animator.</summary>
        static GameObject ResolveBody(GuardPlaceholder guard)
        {
            var root = guard.gameObject;
            if (root == null) return null;

            string rn = root.name;
            if (rn.Contains("Body") || rn.Contains("GuardModel")) return root;

            foreach (Transform child in root.transform)
            {
                if (child == null) continue;
                string cn = child.name;
                if (cn.Contains("Body") || cn.Contains("GuardModel")) return child.gameObject;
            }

            var anim = root.GetComponentInChildren<Animator>();
            return anim != null ? anim.gameObject : null;
        }

        /// <summary>
        /// 바디 GO(descendants 포함)에서 후보 이름과 일치하는 본 Transform 탐색.
        /// 매칭 순서: 정확 일치 → 대소문자 무시 일치 → 부분 포함. (첫 매칭 반환)
        /// </summary>
        static Transform FindBoneOnTarget(GameObject body, string[] names)
        {
            if (body == null || names == null || names.Length == 0) return null;
            var ts = body.GetComponentsInChildren<Transform>(true);

            // 1) 정확 일치
            foreach (var t in ts)
                foreach (var n in names)
                    if (t.name == n) return t;

            // 2) 대소문자 무시 일치
            foreach (var t in ts)
                foreach (var n in names)
                    if (string.Equals(t.name, n, System.StringComparison.OrdinalIgnoreCase)) return t;

            // 3) 부분 포함
            foreach (var t in ts)
            {
                string low = t.name.ToLowerInvariant();
                foreach (var n in names)
                    if (low.Contains(n.ToLowerInvariant())) return t;
            }
            return null;
        }
    }
}
