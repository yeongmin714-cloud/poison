using UnityEngine;
using ProjectName.Core;

namespace ProjectName.Systems
{
    /// <summary>
    /// [130차 P3] 획득 연출 손끝 GLB 리졸버(static) — 아이템 id → 시각 GLB 결정론 매핑 + 로드.
    ///
    /// 매핑 계약(결정론 — 입력 같으면 경로 항상 같음):
    ///  - id 접두 "fish_glb_" → FishCatalog.GlbPathByKey(키) — 물고기 333종 GLB 직결.
    ///  - id 접두 "crop_"(수확물/씨앗) → CropCatalog.GlbPath(인덱스) — 작물 100종 GLB 직결.
    ///  - 약초 계열(herb_yakcho/herb_{색}) → HerbType 색 매핑(red→herb_red, purple→herb_purple,
    ///    yellow→herb_gold, silver→herb_blue, green/기본→herb_green). 색 정보는 id 직결 → 표시명/설명
    ///    키워드 추정 → 추정 불가 시 기본 herb_green 순으로 판정.
    ///  - mat_wood → UserProvided/stake.glb([130차 임시] — 목재 단품 GLB 부재 폴백).
    ///  - mat_stone → Resources IdyllicPrefabs/Rocks 첫 프리팹([130차 임시] — 이름순 결정론).
    ///  - 무기(weapon_{type}_{tier}) → UserProvided/{tier}_{type}.glb(존재분만 — 파일 부재 조합은 null).
    ///  - 방어구/부속(id = GLB 파일명 관례) → 존재 화이트리스트 통과분만(존재분만).
    ///  - 음식 → 표 파일명 매핑(존재분만).
    ///  - [172차] 왕실 요리 dish_XXX → DishGlbCatalog.ModelKey(요리명 어미 → GLB 버킷 17종 공유).
    ///    표시 시 재료 카테고리 hue 틴트. 미매칭 null → 호출처 폴백.
    ///  - [144차 P9-ACQ] fruit_apple → CropCatalog "apple" GLB(crop-apple.glb 실측 존재).
    ///    flower_wild → nature 데이지 클럼프 GLB(실측 존재, 에디터 전용). wood_dagger → GLB 실측 존재
    ///    확인으로 MissingWeaponGlbKeys 제외 해제. GLB 실측 부재 id(광석류 등)는 매핑하지 않는다 —
    ///    null 반환 → 호출처(AcquisitionCinema) 아이콘+텍스트 폴백(143차 감사 §2-1① 승인 방향).
    ///  - [163차] 약초 아이템 id(A1~P10 — HerbDatabase 40종, HerbPickup이 DB id 원문 지급) →
    ///    UserProvided/{id 소문자}.glb 직결(Resources 규칙). herb_* 색 id 매핑 경로와 무충돌(별개 계열).
    ///  - [165차] 음식 재료 → ResolveIngredientGlbFile 결정론 직결: 몬스터 재료 23종(monster_meat_*)과
    ///    수렴 고기 meat_*는 버킷 GLB(meat_bucket_{regular|reptile|poultry|slime|flesh|mystic}) 공유,
    ///    기존 단품 고기 6종(meat_rabbit/wolf/boar/raw/grilled/horse)은 1:1, GLB 실측 존재 12종은
    ///    id 그대로 패스스루. 버킷은 베이크 단계에서 hue가 구워진 파생본 — MPB 틴트 미적용(이중 틴트 방지).
    ///
    /// 로드 계약: #if UNITY_EDITOR AssetDatabase 우선 → 실패 시 Resources 폴백(경로 매핑에 Resources
    /// 후보가 있을 때만) → 최종 실패 시 null 반환(연출 중단 없음 — [144차 P9-ACQ] 호출처 아이콘+텍스트 폴백).
    /// 매핑 실패/미상 id → null.
    ///
    /// [130차 임시] 매핑 테이블은 public static — 사용자 GLB 준비 시 해당 줄 1줄 교체로 대응.
    /// </summary>
    public static class AcquisitionItemVisualResolver
    {
        // ===== [130차 임시] 매핑 테이블(public static — 사용자 GLB 교체 1줄 대응) =====

        /// <summary>[130차 임시] 목재 단품 GLB 부재 → 말뚝 GLB 대용. 사용자 목재 GLB 준비 시 이 2줄만 교체.</summary>
        public static string MatWoodEditorPath = "Assets/Resources/Models/UserProvided/stake.glb";
        public static string MatWoodResourcesPath = "Models/UserProvided/stake";

        /// <summary>[130차 임시] 석재 단품 GLB 부재 → Resources 바위 프리팹 첫 종(이름순 결정론). 사용자 GLB 준비 시 교체.</summary>
        public static string MatStoneResourcesFolder = "IdyllicPrefabs/Rocks";

        /// <summary>UserProvided GLB 루트(Resources 키 / 에디터 에셋 경로) — GLB 추가 시 위치 계약.</summary>
        public const string UserProvidedResourcesDir = "Models/UserProvided";
        public const string UserProvidedEditorDir = "Assets/Resources/Models/UserProvided";

        /// <summary>[144차 P9-ACQ] 들꽃 폴백 GLB — nature 폴더 실측 파일(결정론 단일 경로). Resources 밖(에디터 전용).</summary>
        public const string FlowerWildEditorPath =
            "Assets/새로운 glb/nature/angular-common-nature-flowering-daisy-clump-streamline-normal.glb";

        /// <summary>방어구/부속 GLB 화이트리스트(id = GLB 파일명 관례 — PlayerInventory 4티어 전종 중 실존 파일만, 존재분만).</summary>
        public static readonly string[] KnownGearGlbKeys =
        {
            "wood_armor", "steel_armor", "stone_armor", "crystal_armor",
            "wood_helmet", "steel_helmet", "stone_helmet", "crystal_helmet",
            "wood_boot_left", "wood_boot_right", "steel_boot_left", "steel_boot_right",
            "stone_boot_left", "stone_boot_right", "crystal_boot_left", "crystal_boot_right",
            "wood_glove_left", "wood_glove_right", "steel_glove_left", "steel_glove_right",
            "stone_glove_left", "stone_glove_right", "crystal_glove_left", "crystal_glove_right",
            "wood_shield",                                                    // wood만 존재(PlayerInventory 주석 계약)
            "wood_gas_mask", "steel_gas_mask", "stone_gas_mask",              // crystal 부재(존재분만)
            "wood_chemical_pack", "steel_chemical_pack", "stone_chemical_pack",
        };

        /// <summary>무기 타입/티어 조합 — weapon_{type}_{tier} id 파싱 대상.</summary>
        public static readonly string[] WeaponTypes = { "sword", "spear", "bow", "dagger" };
        public static readonly string[] WeaponTiers = { "wood", "steel", "stone", "crystal" };

        /// <summary>조합은 가능하지만 GLB 파일이 없는 무기 키(존재분만 — 부재 조합 매핑 배제).</summary>
        /// <summary>[144차 P9-ACQ] wood_dagger.glb 실측 존재 확인 → 제외 해제(빈 배열 유지 — 향후 부재 조합 발견 시 추가).</summary>
        public static readonly string[] MissingWeaponGlbKeys = { };

        /// <summary>음식 토큰 → UserProvided GLB 파일명(확장자 제외, 존재분만).</summary>
        public static readonly (string token, string file)[] FoodGlbByToken =
        {
            ("grilled", "grilled_skin"),
            ("roasted", "roasted_chicken"),
            ("soup",    "soup"),
            ("tempura", "tempura"),
            ("yakitori", "yakitori_skewer"),
            ("puding",  "puding"),
            ("pudding", "puding"),
        };

        /// <summary>약초 id 직결 집합 — 이 집합만 약초 색 매핑 경로로 진입(씨앗/미상 id는 null).</summary>
        public static readonly string[] HerbGlbIds =
        {
            "herb_yakcho", "herb_red", "herb_purple", "herb_yellow",
            "herb_gold", "herb_silver", "herb_blue", "herb_green",
        };

        // ===== [165차] 음식 재료 GLB 직결 집합 — 몬스터 재료(A)·수렴 고기(B)·패스스루(C) =====
        //
        // 버킷 파일명 계약: meat_bucket_{regular|reptile|poultry|slime|flesh|mystic}.glb
        // (Assets/Resources/Models/UserProvided/ — 베이크 파이프라인 산출물, resolver는 파일명만 참조.
        //  실측 존재는 IngredientGlbCoverageTests가 잠금.)
        //
        // 버킷 승계 원칙: monsterId → RecipeCatalog.MonsterGroups에서 그 몬스터의 재료 카테고리
        // (동일 몬스터 파생 재료와 같은 버킷 — 시각 계열 일관). 예외: shadow_assassin은 대응 재료가
        // 없어 휴먼형 살점 계열(flesh) 배정. [주의] 부모 조사 예시의 minotaur→regular는
        // MonsterGroups의 "미노타우로스 뿔"(Mystic)과 상충 — 재료 카테고리 일관 원칙을 따라 mystic 배정.
        //
        // hue 틴트: 버킷 GLB는 베이크 단계에서 카테고리 hue가 이미 구워진 파생본이므로 LoadVisual에서
        // MPB 틴트를 추가로 적용하지 않는다(이중 틴트 방지 — LoadVisual dish 블록 하단 주석 참조).

        /// <summary>[165차-A] 몬스터 재료 23종(id = monster_meat_&lt;SanitizeId(한글명)&gt;) → 버킷 키.
        /// id는 유니크 — SanitizeId 역매핑(공백 복원 추정) 대신 전수 명시 매핑이 계약상 안전.
        /// 순서는 RecipeCatalog.MonsterGroups 선언 순서와 동일(테스트가 원본 데이터 정합을 잠금).</summary>
        public static readonly (string id, string bucket)[] MonsterMeatBucketById =
        {
            ("monster_meat_토끼고기",        "meat_bucket_regular"),   // 보통 육류
            ("monster_meat_늑대고기",        "meat_bucket_regular"),
            ("monster_meat_멧돼지고기",      "meat_bucket_regular"),
            ("monster_meat_사슴고기",        "meat_bucket_regular"),
            ("monster_meat_뱀고기",          "meat_bucket_reptile"),   // 파충류·용
            ("monster_meat_악어고기",        "meat_bucket_reptile"),
            ("monster_meat_화염도마뱀고기",  "meat_bucket_reptile"),
            ("monster_meat_용의_고기",       "meat_bucket_reptile"),   // SanitizeId 공백→_
            ("monster_meat_까마귀고기",      "meat_bucket_poultry"),   // 조류·익룡
            ("monster_meat_그리폰고기",      "meat_bucket_poultry"),
            ("monster_meat_박쥐고기",        "meat_bucket_poultry"),
            ("monster_meat_슬라임_점액",     "meat_bucket_slime"),     // 점액·피·액체
            ("monster_meat_트롤_혈액",       "meat_bucket_slime"),
            ("monster_meat_정령의_즙",       "meat_bucket_slime"),
            ("monster_meat_오우거_살점",     "meat_bucket_flesh"),     // 살점·잔해
            ("monster_meat_밴시_살점",       "meat_bucket_flesh"),
            ("monster_meat_만티코어_살점",   "meat_bucket_flesh"),
            ("monster_meat_거대쥐_꼬리",     "meat_bucket_flesh"),
            ("monster_meat_내장_조각",       "meat_bucket_flesh"),
            ("monster_meat_골렘_심장",       "meat_bucket_mystic"),    // 영묘·뿔·비늘
            ("monster_meat_전기_가시",       "meat_bucket_mystic"),
            ("monster_meat_미노타우로스_뿔", "meat_bucket_mystic"),
            ("monster_meat_샐러맨더_비늘",   "meat_bucket_mystic"),
        };

        /// <summary>[165차-B] 수렴 고기 meat_&lt;monsterId&gt;(AnimalAI.SetAutoDrops 기본 드랍) → 버킷 키.
        /// MonsterDatabase 22종 키 중 rabbit/wolf/boar 제외 전수 — 3종은 아래 DirectMeatGlbIds 단품 직결.
        /// monsterId → 버킷은 MonsterGroups 재료 카테고리 승계(위 원칙).</summary>
        public static readonly (string monsterId, string bucket)[] MeatBucketByMonsterId =
        {
            ("deer",               "meat_bucket_regular"),   // 사슴고기(보통 육류)
            ("poison_snake",       "meat_bucket_reptile"),   // 뱀고기
            ("swamp_croc",         "meat_bucket_reptile"),   // 악어고기
            ("fire_lizard",        "meat_bucket_reptile"),   // 화염도마뱀고기
            ("bat",                "meat_bucket_poultry"),   // 박쥐고기
            ("crow",               "meat_bucket_poultry"),   // 까마귀고기
            ("griffin",            "meat_bucket_poultry"),   // 그리폰고기
            ("slime",              "meat_bucket_slime"),     // 슬라임 점액
            ("forest_spirit",      "meat_bucket_slime"),     // 정령의 즙
            ("wild_troll",         "meat_bucket_slime"),     // 트롤 혈액
            ("giant_rat",          "meat_bucket_flesh"),     // 거대쥐 꼬리
            ("ogre",               "meat_bucket_flesh"),     // 오우거 살점
            ("banshee",            "meat_bucket_flesh"),     // 밴시 살점
            ("manticore",          "meat_bucket_flesh"),     // 만티코어 살점
            ("shadow_assassin",    "meat_bucket_flesh"),     // 대응 재료 부재 — 휴먼형 살점 계열
            ("stone_golem",        "meat_bucket_mystic"),    // 골렘 심장
            ("electric_porcupine", "meat_bucket_mystic"),    // 전기 가시
            ("minotaur",           "meat_bucket_mystic"),    // 미노타우로스 뿔
            ("salamander",         "meat_bucket_mystic"),    // 샐러맨더 비늘
        };

        /// <summary>[165차-B] 기존 단품 GLB와 id가 1:1인 수렴/연출 고기 — id = GLB 파일명(확장자 제외).
        /// rabbit/wolf/boar는 AnimalAI 특수 케이스 3종, raw/grilled/horse는 기존 유저 GLB 존재분.
        /// [주의] meat_grilled는 기존 음식 토큰 스캔("grilled" → grilled_skin)을 본 집합이 선점해
        /// 단품 GLB(meat_grilled.glb, [176차] 수용분)로 교체 — 아이콘 경로와 시각 정합.</summary>
        public static readonly string[] DirectMeatGlbIds =
        {
            "meat_rabbit", "meat_wolf", "meat_boar",
            "meat_raw", "meat_grilled", "meat_horse",
        };

        /// <summary>[165차-C] GLB 실측 존재 + id 그대로 파일명 — 패스스루 집합(12종).
        /// 부모 조사 헤더 표기 "16종" 대비 나열 목록 실측 12종( fish 3 + 약초 씨앗 5 + seed_herb +
        /// fruit_apple_seed + cook_01 + drugged_cook_01 ). 이 집합 외 id는 패스스루하지 않는다
        /// (위조 경로 금지 — [144차 P9-ACQ] null 계약 승계).</summary>
        public static readonly string[] IngredientPassthroughGlbIds =
        {
            "fish_common", "fish_rare", "fish_legendary",
            "herb_seed_red", "herb_seed_purple", "herb_seed_yellow",
            "herb_seed_silver", "herb_seed_green", "seed_herb",
            "fruit_apple_seed", "cook_01", "drugged_cook_01",
        };

        // ===== 공개 API =====

        /// <summary>손끝 연출용 시각 프리팹 로드 — 에디터 AssetDatabase → Resources 폴백 → null(GLB 생략).
        /// [150차 P1] 반환 계약 변경: 에셋이 아니라 씬 인스턴스를 반환한다. 기존에는 AssetDatabase/Resources 로드
        /// 결과(프리팹 에셋)를 그대로 반환해, 호출처(AttachFloatItem)의 SetParent가 "Transform resides in a
        /// Prefab asset and cannot be set" 로 차단되어 GLB가 화면에 부유하지 않았다(150차 Editor.log 4회 실측).</summary>
        public static GameObject LoadVisual(PlayerInventory.ItemData item)
        {
            if (item == null) return null;
            string id = item.id ?? string.Empty;

            GameObject go = null;
            string editorPath = ResolveEditorAssetPath(item);
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(editorPath))
                go = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(editorPath);
#endif

            // Resources 폴백 — 경로 매핑에 Resources 후보가 있을 때만(연출 중단 없음 계약).
            if (go == null)
            {
                if (id == "mat_stone")
                {
                    // [130차 임시] 석재 단품 GLB 부재 — Resources Rocks 첫 프리팹(이름순 Ordinal 결정론).
                    var rocks = Resources.LoadAll<GameObject>(MatStoneResourcesFolder);
                    if (rocks != null && rocks.Length > 0)
                    {
                        System.Array.Sort(rocks, (a, b) => string.CompareOrdinal(a != null ? a.name : "", b != null ? b.name : ""));
                        go = rocks[0];
                    }
                }
                else
                {
                    string resPath = ResolveResourcesPath(item);
                    if (!string.IsNullOrEmpty(resPath))
                        go = Resources.Load<GameObject>(resPath);
                }
            }

            // [150차 P1] 반환 시점 유일화 — 에셋 그대로가 아니라 씬 인스턴스로 복제해 반환
            // (에디터 AssetDatabase / Resources 폴백 경로 모두 동일 계약 — Load 결과도 에셋이므로).
            GameObject instance = InstantiateSceneInstance(go);   // 실패 시 null — 호출처(연출)는 GLB 생략 + 패널/카메라만 진행

            // [172차] 왕실 요리 dish_XXX — 재료 카테고리 hue 틴트(에디터/Resources 양 경로 공통, MPB만).
            if (instance != null && id.StartsWith(DishGlbCatalog.DishPrefix, System.StringComparison.Ordinal))
                DishGlbCatalog.ApplyTint(instance, DishGlbCatalog.TintFor(DishGlbCatalog.CatsFor(id)));

            // [165차] 음식 재료(몬스터 재료 버킷/수렴 고기/C그룹 패스스루)는 MPB 틴트를 적용하지 않는다 —
            // 버킷 GLB가 베이크 단계에서 카테고리 hue를 이미 구운 파생본이므로 여기서 ApplyTint를
            // 재적용하면 이중 틴트로 색이 과포화된다. dish_XXX 경로만 ApplyTint를 유지한다.

            return instance;
        }

        /// <summary>[150차 P1] 에셋 → 씬 인스턴스 복제 — LoadVisual 반환은 항상 씬 오브젝트(부모 재설정 가능).
        /// 프리팹 에셋 자체를 반환하면 호출처 SetParent가 유니티 데이터 무결성 가드로 차단된다(150차 실측).</summary>
        private static GameObject InstantiateSceneInstance(GameObject asset)
        {
            return asset != null ? Object.Instantiate(asset) : null;   // [150차 P1] Instantiate 일관 적용
        }

        /// <summary>에디터 AssetDatabase 로드용 전체 경로(없으면 null) — 결정론. 순수 판정(EditMode 테스트 대상).</summary>
        public static string ResolveEditorAssetPath(PlayerInventory.ItemData item)
        {
            string res = ResolveResourcesPath(item);
            if (item == null) return null;
            string id = item.id ?? string.Empty;

            if (id.StartsWith("fish_glb_"))
                return FishCatalog.GlbPathByKey(id.Substring("fish_glb_".Length));   // Assets/새로운 glb/crops-fish/...

            if (id.StartsWith("crop_"))
            {
                string key = id.Substring("crop_".Length);
                if (key.EndsWith("_seed")) key = key.Substring(0, key.Length - "_seed".Length);
                int idx = CropCatalog.IndexOf(key);
                return idx >= 0 ? CropCatalog.GlbPath(idx) : null;
            }

            // [144차 P9-ACQ] fruit_apple — 사과 GLB 실측 존재(crops-fish/crop-apple.glb) → CropCatalog 경로 재사용.
            if (id == "fruit_apple")
            {
                int appleIdx = CropCatalog.IndexOf("apple");
                return appleIdx >= 0 ? CropCatalog.GlbPath(appleIdx) : null;
            }

            // [144차 P9-ACQ] flower_wild — 들꽃 폴백 GLB 실측 존재(nature 데이지 클럼프) → 에디터 전용 경로.
            if (id == "flower_wild")
                return FlowerWildEditorPath;

            // [172차] 왕실 요리 dish_XXX — 요리명 어미 → GLB 버킷(DishGlbCatalog). 미매칭 null → 호출처 폴백.
            if (id.StartsWith(DishGlbCatalog.DishPrefix, System.StringComparison.Ordinal))
            {
                string dishKey = DishGlbCatalog.ModelKey(id);
                return !string.IsNullOrEmpty(dishKey) ? UserProvidedEditorDir + "/" + dishKey + ".glb" : null;
            }

            if (System.Array.IndexOf(HerbGlbIds, id) >= 0)
                return UserProvidedEditorDir + "/" + ResolveHerbGlbKey(id, item.displayName, item.description) + ".glb";

            // [163차] 약초 아이템 id(A1~P10 — HerbDatabase 40종) → UserProvided/{id 소문자}.glb 직결.
            // herb_* 색 id(위 분기)와 무충돌 — 형상이 다른 별개 계열. 씨앗은 IsHerbItemId 비매칭
            // (판정기 계약 유지)이며 아래 [165차] 재료 직결 분기가 단품 GLB로 해석한다. 미상 id는 null 유지.
            if (IsHerbItemId(id))
                return UserProvidedEditorDir + "/" + id.ToLowerInvariant() + ".glb";

            // [165차] 음식 재료 직결 — 몬스터 재료 23종(A)·수렴 고기 meat_*(B)·C그룹 패스스루(C).
            // 음식 토큰 스캔보다 선행 — meat_grilled가 "grilled" 토큰으로 grilled_skin에 흡수되는
            // 구매칭을 단품 GLB로 교체(위 DirectMeatGlbIds 주석).
            string ingredientFile = ResolveIngredientGlbFile(id);
            if (ingredientFile != null)
                return UserProvidedEditorDir + "/" + ingredientFile + ".glb";

            if (id == "mat_wood") return MatWoodEditorPath;   // [130차 임시]
            if (id == "mat_stone") return null;               // Resources 폴더 스캔 전용 — 에디터 단일 경로 없음

            if (id.StartsWith("weapon_"))
            {
                string weaponKey = ResolveWeaponGlbKey(id);
                return weaponKey != null ? UserProvidedEditorDir + "/" + weaponKey + ".glb" : null;
            }

            if (System.Array.IndexOf(KnownGearGlbKeys, id) >= 0)
                return UserProvidedEditorDir + "/" + id + ".glb";

            string foodFile = ResolveFoodGlbFile(id);
            return foodFile != null ? UserProvidedEditorDir + "/" + foodFile + ".glb" : null;
        }

        /// <summary>Resources 로드 키(없으면 null) — Resources 폴백 경로 매핑. 순수 판정(EditMode 테스트 대상).</summary>
        public static string ResolveResourcesPath(PlayerInventory.ItemData item)
        {
            if (item == null) return null;
            string id = item.id ?? string.Empty;

            if (id.StartsWith("fish_glb_") || id.StartsWith("crop_"))
                return null;   // crops-fish GLB는 Resources 밖(에디터 전용 경로) — 폴백 후보 없음

            // [144차 P9-ACQ] fruit_apple(crops-fish)/flower_wild(nature) GLB도 Resources 밖 — 폴백 후보 없음.
            if (id == "fruit_apple" || id == "flower_wild")
                return null;

            // [172차] 왕실 요리 dish_XXX — UserProvided GLB 버킷(리소스 폴백 후보). 미매칭 null.
            if (id.StartsWith(DishGlbCatalog.DishPrefix, System.StringComparison.Ordinal))
            {
                string dishKey = DishGlbCatalog.ModelKey(id);
                return !string.IsNullOrEmpty(dishKey) ? UserProvidedResourcesDir + "/" + dishKey : null;
            }

            if (System.Array.IndexOf(HerbGlbIds, id) >= 0)
                return UserProvidedResourcesDir + "/" + ResolveHerbGlbKey(id, item.displayName, item.description);

            // [163차] 약초 아이템 id(A1~P10) → Resources 키 {id 소문자} — UserProvided GLB 폴백 후보.
            if (IsHerbItemId(id))
                return UserProvidedResourcesDir + "/" + id.ToLowerInvariant();

            // [165차] 음식 재료 직결 — UserProvided 동일 버킷/단품 GLB(Resources 폴백 후보).
            string ingredientFileRes = ResolveIngredientGlbFile(id);
            if (ingredientFileRes != null)
                return UserProvidedResourcesDir + "/" + ingredientFileRes;

            if (id == "mat_wood") return MatWoodResourcesPath;   // [130차 임시]
            if (id == "mat_stone") return null;                  // 폴더 스캔 — LoadVisual 전용 처리

            if (id.StartsWith("weapon_"))
            {
                string weaponKey = ResolveWeaponGlbKey(id);
                return weaponKey != null ? UserProvidedResourcesDir + "/" + weaponKey : null;
            }

            if (System.Array.IndexOf(KnownGearGlbKeys, id) >= 0)
                return UserProvidedResourcesDir + "/" + id;

            string foodFile = ResolveFoodGlbFile(id);
            return foodFile != null ? UserProvidedResourcesDir + "/" + foodFile : null;
        }

        /// <summary>
        /// 약초 색 매핑 결정론 — id 직결(red/purple/yellow|gold/silver|blue/green) → 표시명/설명 색 키워드
        /// 추정(빨간/보라/노란·황혼/은빛/초록) → 추정 불가 시 기본 herb_green([130차] 계약).
        /// </summary>
        public static string ResolveHerbGlbKey(string id, string displayName, string description)
        {
            switch (id)
            {
                case "herb_red": return "herb_red";
                case "herb_purple": return "herb_purple";
                case "herb_yellow":
                case "herb_gold": return "herb_gold";      // [130차] HerbType.Yellow ↔ GLB herb_gold
                case "herb_silver":
                case "herb_blue": return "herb_blue";      // [130차] HerbType.Silver ↔ GLB herb_blue
                case "herb_green": return "herb_green";
            }

            // [130차] 색 정보 추정 — publish displayName/description 텍스트에서 키워드 판정.
            string text = (displayName ?? string.Empty) + " " + (description ?? string.Empty);
            if (text.Contains("빨간") || text.Contains("빨강")) return "herb_red";
            if (text.Contains("보라")) return "herb_purple";
            if (text.Contains("노란") || text.Contains("노랑") || text.Contains("황혼")) return "herb_gold";
            if (text.Contains("은빛") || text.Contains("은색")) return "herb_blue";
            if (text.Contains("초록") || text.Contains("녹색")) return "herb_green";
            return "herb_green";   // [130차] 색 정보 추정 불가 → 기본 herb_green
        }

        /// <summary>
        /// [163차] 약초 아이템 id 판정 — HerbDatabase 40종 id(A1~P10) 등록분과의 정확 일치(Ordinal)만 참.
        /// 단일소스 원칙: 패턴 추정 없이 DB 등록분 매칭 — 씨앗/색 id(herb_*)/미상 id는 비매칭 → 기존 null 계약 유지.
        /// </summary>
        public static bool IsHerbItemId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            var herbs = ProjectName.Core.Data.HerbDatabase.AllHerbs;
            for (int i = 0; i < herbs.Count; i++)
                if (string.Equals(herbs[i].id, id, System.StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>weapon_{type}_{tier} → {tier}_{type} GLB 키(파일 부재 조합은 null — 존재분만).</summary>
        public static string ResolveWeaponGlbKey(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var parts = id.Split('_');
            if (parts.Length != 3) return null;
            string type = parts[1];
            string tier = parts[2];
            if (System.Array.IndexOf(WeaponTypes, type) < 0) return null;
            if (System.Array.IndexOf(WeaponTiers, tier) < 0) return null;
            string key = tier + "_" + type;
            if (System.Array.IndexOf(MissingWeaponGlbKeys, key) >= 0) return null;   // wood_dagger 등 파일 부재
            return key;
        }

        /// <summary>음식 id 토큰 → GLB 파일명(존재분만 — 미상 null).</summary>
        public static string ResolveFoodGlbFile(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            string low = id.ToLowerInvariant();
            foreach (var pair in FoodGlbByToken)
                if (low.Contains(pair.token)) return pair.file;
            return null;
        }

        /// <summary>
        /// [165차] 음식 재료 id → UserProvided GLB 파일명(확장자 제외). 미상 → null. 결정론.
        /// 우선순위: 몬스터 재료 23종(A) → 단품 고기 6종(B-1:1) → 수렴 고기 meat_&lt;monsterId&gt;(B-버킷)
        /// → C그룹 패스스루. 순수 판정(EditMode 테스트 대상 — 에디터/Resources 양 경로가 공유).
        /// </summary>
        public static string ResolveIngredientGlbFile(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;

            // A그룹 — 몬스터 재료 23종 → 버킷(정확 일치, Ordinal).
            for (int i = 0; i < MonsterMeatBucketById.Length; i++)
                if (MonsterMeatBucketById[i].id == id) return MonsterMeatBucketById[i].bucket;

            // B그룹 1:1 — 기존 단품 GLB(id = 파일명).
            if (System.Array.IndexOf(DirectMeatGlbIds, id) >= 0) return id;

            // B그룹 버킷 — meat_<monsterId>(AnimalAI 기본 드랍). monsterId 미등록 → null(위조 경로 금지).
            if (id.Length > "meat_".Length && id.StartsWith("meat_", System.StringComparison.Ordinal))
            {
                string monsterId = id.Substring("meat_".Length);
                for (int i = 0; i < MeatBucketByMonsterId.Length; i++)
                    if (MeatBucketByMonsterId[i].monsterId == monsterId) return MeatBucketByMonsterId[i].bucket;
                return null;
            }

            // C그룹 — 패스스루 화이트리스트(id 그대로 파일명).
            if (System.Array.IndexOf(IngredientPassthroughGlbIds, id) >= 0) return id;

            return null;
        }
    }
}
