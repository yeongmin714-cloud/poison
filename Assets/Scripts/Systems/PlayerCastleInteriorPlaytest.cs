using UnityEngine;
using ProjectName.Core;

namespace ProjectName.Systems
{
    /// <summary>
    /// Test bootstrap for the dedicated player-owned castle interior playtest scene.
    /// </summary>
    public sealed class PlayerCastleInteriorPlaytest : MonoBehaviour
    {
        public const string TestSceneName = "Test_PlayerCastleInterior";
        private const float RoomWidth = PlayerCastleInteriorBuilder.RoomWidth;
        private const float RoomHeight = PlayerCastleInteriorBuilder.RoomHeight;
        private const float RoomDepth = PlayerCastleInteriorBuilder.RoomDepth;

        private void Awake()
        {
            if (gameObject.scene.name != TestSceneName)
                return;

            BuildPlayableTestInterior();
        }

        /// <summary>[44차] 전용 씬 언로드 시 실내 플래그 복구 — MainScene 복귀 후 잔존 방지.</summary>
        private void OnDestroy()
        {
            if (gameObject.scene.name == TestSceneName)
                UITransitionState.IndoorActive = false;
        }

        private static void EnsureWarehouseSystem()
        {
            if (WarehouseSystem.Instance != null) return;

            var warehouseObject = new GameObject("PlayerCastlePlaytestWarehouseSystem");
            warehouseObject.AddComponent<WarehouseSystem>();
        }

        private static void BuildPlayableTestInterior()
        {
            // [2026-10-10 P1] 씬 직사광 소등 — IndoorScene 직사광 0(7차 소등)과 정합.
            //   본 씬의 PlaytestDirectionalLight(1.15+Soft)가 천장 비활성화로 실내를 직사해
            //   성내부 암전 무드/디더링 계약을 무력화했다. 런타임 소등 — 씬 복제에도 유지.
            NeutralizeSceneSunlights();
            // [44차] 전용 씬도 실내 상태로 진입 — BedRestEnforcer/자가수리 스윕/P14 이동 게이트 등
            //   IndoorActive 소비 시스템 전반이 실내 계약으로 작동한다(플래그 미세팅으로
            //   강제자/스윕이 잠자 병사가 서 있던 원인 차단). OnDestroy에서 복구.
            UITransitionState.IndoorActive = true;
            EnsureWarehouseSystem();
            EnsureConstructionManager();   // [건설부트] U키 건설 창(ConstructionWindowUTK)의 배치 확정이 소비하는 인스턴스 보장
            GameObject testPlayer = EnsureTestPlayer();
            // [인벤부트] I키 인벤 창 개방 체인 — 씬 부트 Mono 1건뿐이라 GameSetup의 인벤 UI 생성이 없는
            //   본 씬 전용 Ensure(Test_10 체인 대조는 EnsureInventoryUi 주석 참조).
            EnsureInventoryUi(testPlayer);
            EnsureGuardSystems();   // [38차] 병사배치 UI 실증 — GuardManager/GuardTaskSystem 보장
            GameObject room = PlayerCastleInteriorBuilder.BuildPlayerCastleInterior("Empire", 0);
            if (room == null)
            {
                Debug.LogError("[PlayerCastleInteriorPlaytest] PlayerCastleInteriorBuilder returned null.");
            }
            else
            {
                // Resources/Indoor/floor_flagstone; dimensions match builder room.
                IndoorMaterialFactory.ApplyToRoom(room, RoomWidth, RoomHeight, RoomDepth);

                Transform ceiling = room.transform.Find("Ceiling");
                if (ceiling == null)
                {
                    Debug.LogWarning("[PlayerCastleInteriorPlaytest] Room has no Ceiling transform to hide.");
                }
                else
                {
                    MeshRenderer ceilingRenderer = ceiling.GetComponent<MeshRenderer>();
                    if (ceilingRenderer == null)
                        Debug.LogWarning("[PlayerCastleInteriorPlaytest] Room Ceiling has no MeshRenderer to disable.");
                    else
                        ceilingRenderer.enabled = false;
                }

                Transform floor = room.transform.Find("Floor");
                MeshRenderer floorRenderer = floor != null ? floor.GetComponent<MeshRenderer>() : null;
                Material floorMaterial = floorRenderer != null ? floorRenderer.sharedMaterial : null;
                bool applied = floorMaterial != null && floorMaterial.mainTexture == IndoorTextureLoader.Floor;
                Debug.Log($"[PlayerCastleInteriorPlaytest] HQ floor loaded={IndoorTextureLoader.Floor != null}, applied={applied}, " +
                          $"UV tiling={(floorMaterial != null ? floorMaterial.mainTextureScale.ToString() : "n/a")}");

                // [35차] 병사 배치 실증 — 배럭 지휘탁자 주변 아군 3명. 실게임 경로
                //   (IndoorSceneTransition → TerritoryBuilder.SpawnInteriorAlliedGuards)와 동일 위임이라
                //   CreateGuard/GuardPlaceholder/SoldierIdlePose 체인이 실내에서 작동하는지 그대로 검증된다.
                TerritoryBuilder.SpawnInteriorAlliedGuards(room, "Empire", 3);

                // [연습더미] 아군만 스폰되던 본 씬에 좌클릭 공격 연습 대상 공급(스폰 지점 근방 전방 2기).
                SpawnTrainingDummies(room);
                // [재료지급] 건설 창 실증용 재료 5종 — 1회성 가드(셋업 재호출 중복 지급 차단).
                GrantConstructionMaterials();
            }

            EnsureCamera();
            Debug.Log("[PlayerCastleInteriorPlaytest] Empire player-castle interior ready. WASD/arrow keys move.");
        }

        /// <summary>[38차] 병사배치 UI 실증 전제 — GuardManager(씬 싱글턴)+GuardTaskSystem 보장.
        ///   TestTerritorySetup 선례(TestAllInOneSetup:272)와 동일 수동 생성.</summary>
        private static void EnsureGuardSystems()
        {
            if (GuardManager.Instance == null)
            {
                var gmGO = new GameObject("GuardManager");
                gmGO.AddComponent<GuardManager>();
                Debug.Log("[PlayerCastleInteriorPlaytest] GuardManager 생성(실내 테스트)");
            }
            GuardTaskSystem.Ensure();
        }

        /// <summary>
        /// [전투부트] PlayerCombat/PlayerHealth/PlayerStats/StealthSystem 부트 보장 —
        /// TestTerritoryCombatSetup.SetupPlayer 선례(Test_10 계약)의 null 가드 AddComponent 복제.
        /// 기존 부트가 PlayerMovement/PlayerInventory만 보장해 좌클릭 공격(컴뱃 좌클릭 큐→소비)과
        /// C키 은신이 소비처 부재로 무음 소비됐다. 각 컴포넌트는 자체 Awake 중복 가드 보유(코드 실측)라
        /// 여기서는 부재 여부만 판정한다. AttackSystem은 레거시 별도 경로라 부착하지 않는다.
        /// </summary>
        private static void EnsureCombatComponents(GameObject player)
        {
            if (player == null) return;
            if (player.GetComponent<PlayerCombat>() == null)
                player.AddComponent<PlayerCombat>();
            if (player.GetComponent<PlayerHealth>() == null)
                player.AddComponent<PlayerHealth>();
            if (player.GetComponent<PlayerStats>() == null)
                player.AddComponent<PlayerStats>();
            // StealthSystem — Instance 부재 시 Player에 부착(Awake가 Instance 할당, 중복 가드 내장).
            // TestAllInOneSetup/TestTerritoryCombatSetup의 EnsureStealthSystem 동일 패턴.
            if (StealthSystem.Instance == null && player.GetComponent<StealthSystem>() == null)
                player.AddComponent<StealthSystem>();
        }

        /// <summary>
        /// [건설부트] ConstructionManager 보장 — 본 씬은 부트 Mono 1건뿐이라 씬 배치 0건.
        /// Awake는 Instance 할당 + DontDestroyOnLoad만 수행(외부 의존성 없음 코드 실측)이라
        /// 단독 AddComponent로 부트된다. TestTerritoryCombatSetup 선례와 동일한 Instance null 가드 패턴.
        /// 건설 창(ConstructionWindowUTK)은 RuntimeInitializeOnLoadMethod로 자가부트되어 U키 토글 리스너가
        /// 본 Ensure와 무관하게 살아 있으나, 설계도 배치 확정(TryPlace)과 재료 판정이 본 인스턴스를 소비한다.
        /// </summary>
        private static void EnsureConstructionManager()
        {
            if (ConstructionManager.Instance != null) return;
            var cmGO = new GameObject("ConstructionManager");
            cmGO.AddComponent<ConstructionManager>();
            Debug.Log("[PlayerCastleInteriorPlaytest] ConstructionManager 생성(실내 테스트 건설 부트)");
        }

        // ── [인벤부트] I키 인벤 창 개방 — Test_10(TestTerritoryCombatSetup) 체인 대조 ──
        // 확정 원인: 본 씬은 부트 Mono 1건뿐이라 GameSetup의 인벤 UI 생성이 없고, Test_10의
        // UtkInventoryKeyProbe도 없어 UIInventoryHotkey.InventoryToggleRequestedUTK 이벤트 발화자가
        // 0건 → UTKWireUp.Wire()의 구독이 살아 있어도 I키가 무음 소비됐다.
        //
        // Test_10 대조(TestTerritoryCombatSetup.SetupUITestArena 기준):
        //   ① 레거시 InventoryWindow 부착 — Test_10 미사용(:2623-2628 구식 창 생성 제거, 프로브 경유).
        //      본 씬은 메인씬 GameSetup 선례의 "레거시 창 → Awake 자가 핫키 등록" 체인을 복제한다
        //      (InventoryWindow.Awake:384-388 실측 — 씬에 핫키 부재 시 gameObject에
        //      UIInventoryHotkey AddComponent + Bind, 즉 창 부착만으로 I키 발화자 확보).
        //   ② UTKWireUp.Wire() 리플렉션 호출 — Test_10 동일(:2620 InvokeUtkStatic 경유, 멱등 _wired
        //      가드 내장). Systems asmdef은 UI 참조 불가(asmdef 순환 — Systems↔UI)라 전 경로 리플렉션.
        //   ③ 창 컴포넌트 부착은 Test_10에 없는 최소 Ensure(본 씬 전용) — Test_10은 UTK 프로브 경로.
        //
        // I키 도달 체인: UIInventoryHotkey.Update(I키 상승 에지) → InventoryToggleRequestedUTK 발화
        //   → UTKWireUp 구독(I키 → 인벤+설명 쌍 토글) → UTK 루트 존재 시 InventoryWindowUTK.Open.
        //   UTK 루트는 UIToolkitBootstrap(BeforeSceneLoad 자가부트 실측)이 어느 씬이든 보장한다.
        /// <summary>[인벤부트] 멱등 — Instance 부재 시에만 창 AddComponent(재호출 스킵), 핫키는 씬 스캔
        /// 부재 시에만 직접 부착(중복 부착 방지 — Awake 자가 등록 가드와 동일 판정).</summary>
        private static void EnsureInventoryUi(GameObject player)
        {
            var uiAsm = System.Reflection.Assembly.Load("ProjectName.UI");
            if (uiAsm == null)
            {
                Debug.LogWarning("[PlayerCastleInteriorPlaytest] ProjectName.UI 미발견 — 인벤 UI 부착 생략");
                return;
            }
            var windowType = uiAsm.GetType("ProjectName.UI.InventoryWindow");
            var hotkeyType = uiAsm.GetType("ProjectName.UI.UIInventoryHotkey");
            if (windowType == null || hotkeyType == null)
            {
                Debug.LogWarning("[PlayerCastleInteriorPlaytest] InventoryWindow/UIInventoryHotkey 타입 미발견 — 인벤 UI 부착 생략");
                return;
            }

            // ① 레거시 InventoryWindow 부착(Instance 부재 시) — Awake가 핫키를 자가 등록(자체 Awake 실측).
            var instanceProp = windowType.GetProperty("Instance",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (instanceProp?.GetValue(null) == null)
            {
                var host = player != null ? player : new GameObject("PlayerCastleInteriorInventoryWindow");
                host.AddComponent(windowType);
                Debug.Log("[PlayerCastleInteriorPlaytest] 레거시 InventoryWindow 부착 — Awake가 UIInventoryHotkey 자가 등록(자체 Awake 실측)");
            }

            // ② 핫키 직접 부착 폴백 — 씬에 핫키가 전무한 경우만(Awake 자가 등록 누락/경함 대비).
            //   Bind 없이 AddComponent해도 Update의 Instance 폴백으로 I키 토글이 작동한다(실측).
            if (FindSceneComponent(hotkeyType) == null)
            {
                var hotkeyHost = player != null ? player : new GameObject("PlayerCastleInteriorInventoryHotkey");
                hotkeyHost.AddComponent(hotkeyType);
                Debug.Log("[PlayerCastleInteriorPlaytest] UIInventoryHotkey 직접 부착(Awake 자가 등록 누락 폴백 — Bind 생략, Instance 폴백 토글)");
            }

            // ③ UTKWireUp.Wire() — Test_10과 동일 종단(InvokeUtkStatic 선례 재용). 멱등 호출.
            InvokeUtkStatic(uiAsm, "ProjectName.UI.Toolkit.UTKWireUp", "Wire");
        }

        /// <summary>씬 전체 컴포넌트 스캔(비활성 포함) — 버전 가드 패턴은 본 파일 SpawnTrainingDummies/NeutralizeSceneSunlights 선례와 동일.</summary>
        private static Component FindSceneComponent(System.Type type)
        {
#if UNITY_2022_2_OR_NEWER
            return Object.FindAnyObjectByType(type, FindObjectsInactive.Include) as Component;
#else
            return Object.FindObjectOfType(type, true) as Component;
#endif
        }

        /// <summary>UTK 정적 무인자 메서드 리플렉션 호출(멱등 Ensure용) — TestTerritoryCombatSetup.InvokeUtkStatic
        /// 선례 복제. 실패 시 셋업을 중단하지 않는다(UTKWireUp의 AfterSceneLoad 자가부트가 담보).</summary>
        private static void InvokeUtkStatic(System.Reflection.Assembly uiAsm, string typeName, string methodName)
        {
            var type = uiAsm.GetType(typeName);
            if (type == null)
            {
                Debug.LogWarning($"[PlayerCastleInteriorPlaytest] {typeName} 미발견 — {methodName} 생략(자가부트 의존)");
                return;
            }
            var mi = type.GetMethod(methodName,
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                null, System.Type.EmptyTypes, null);
            mi?.Invoke(null, null);
        }

        /// <summary>
        /// [재료지급] 건설 창 실증용 재료 5종 + 골드 시드 + 식재료·약초 — 1회성 가드(셋업 재호출 중복 지급 차단).
        /// 재료는 설계도 요구 최대치(나무 12/돌 8/철 6/가죽 4/수정 2)의 ConstructionMaterialMultiplier 배.
        /// TryPlace는 재료 5종 + 시공 골드(def.goldCost) + 음식점 허가세(permitFee)를 소비하므로
        /// 골드가 비면 배치 확정이 무음 실패한다 — PlayerStats.AddGold로 소비처까지 보장.
        /// [식재료 시딩] 요리 실증용(RecipeCatalog 카테고리 조합 → CookingWindowUTK 3슬롯) — 사과/당근/
        /// 옥수수/호박/무/붕어/토끼고기. 실제 조합 근거: 사과+토끼고기=dish_116(RecipeCatalog:188
        /// Fruit+RegularMeat)·사과+붕어=dish_050(:122 Fruit+Carp)·당근(RootVeg)+토끼고기=dish_128(:128
        /// RootVeg+RegularMeat) — 표시명이 CookingWindowUTK 카테고리 해석(_cropCat/_fishCat/_monCat)과 정합.
        /// [약초 시딩] 약초=약물 크래프트 용, 요리 제외 — 소비처=연금술대(P4 배선 예정). CookingWindowUTK의
        /// 레시피 카테고리 해석은 Herb를 재료로 취급하지 않아 구조상 요리에서 제외된다.
        /// AddItem은 스택 분할 처리 내장(코드 실측). static 플래그로 셋업 재호출 시 중복 지급 차단 —
        /// 플래그는 도메인 재시작(플레이 세션 시작)에서 리셋되어 세션당 1회 지급 계약.
        /// </summary>
        public const int ConstructionMaterialMultiplier = 10;   // 설계도 최대 요구 ×배율
        public const int GrantWoodAmount = 120;                 // 설계도 최대 나무 요구 ×10
        public const int GrantStoneAmount = 80;                 // 설계도 최대 돌 요구 ×10
        public const int GrantIronAmount = 60;                  // 설계도 최대 철 요구 ×10
        public const int GrantLeatherAmount = 40;               // 설계도 최대 가죽 요구 ×10
        public const int GrantCrystalAmount = 20;               // 설계도 최대 수정 요구 ×10
        public const int PlaytestSeedGold = 10000;              // 시공 골드·허가세 반복 소비용 시드
        public const string PlaytestSeedGoldSource = "interior_playtest_seed";
        // [식재료 시딩 상수] 아이템 정의는 PlayerInventory 단일 소스(표시명 = 카테고리 해석 키).
        public const int GrantFoodAppleCount = 2;               // Fruit_Apple(사과) — Fruit
        public const int GrantCropCarrotCount = 2;              // Crop_Carrot(당근) — RootVeg
        public const int GrantCropCornCount = 2;                // Crop_Corn(옥수수) — Grain
        public const int GrantCropPumpkinCount = 1;             // Crop_Pumpkin(호박) — Veg
        public const int GrantCropRadishCount = 1;              // Crop_Radish(무) — RootVeg
        public const int GrantFishCommonCount = 2;              // Fish_Common(🐟 붕어) — Carp
        public const int GrantRabbitMeatCount = 2;              // 몬스터 재료(토끼고기) — RegularMeat
        // [약초 시딩 상수] 약초=약물 크래프트 용, 요리 제외(연금술대 소비처 — P4 배선).
        public const int GrantHerbRedCount = 5;                 // Herb_Red(치유초)
        public const int GrantHerbYakchoCount = 10;             // Herb_Yakcho(약초 공용)

        private static bool _constructionMaterialsGranted;
        private static void GrantConstructionMaterials()
        {
            if (_constructionMaterialsGranted) return;
            PlayerInventory inv = PlayerInventory.Instance;
            if (inv == null)
            {
                Debug.LogWarning("[PlayerCastleInteriorPlaytest] PlayerInventory 부재 — 재료 지급 스킵");
                return;
            }
            inv.AddItem(PlayerInventory.Mat_Wood, GrantWoodAmount);
            inv.AddItem(PlayerInventory.Mat_Stone, GrantStoneAmount);
            inv.AddItem(PlayerInventory.IronOre, GrantIronAmount);
            inv.AddItem(PlayerInventory.BoarLeather, GrantLeatherAmount);
            inv.AddItem(PlayerInventory.CrystalShard, GrantCrystalAmount);

            // [식재료 지급] 요리 실증용 — 토끼고기는 RecipeCatalog 몬스터 재료 팩토리 경유
            // (PlayerCastleInteriorBuilder 주방 저장고 시딩과 동일 팩토리·조합).
            inv.AddItem(PlayerInventory.Fruit_Apple, GrantFoodAppleCount);
            inv.AddItem(PlayerInventory.Crop_Carrot, GrantCropCarrotCount);
            inv.AddItem(PlayerInventory.Crop_Corn, GrantCropCornCount);
            inv.AddItem(PlayerInventory.Crop_Pumpkin, GrantCropPumpkinCount);
            inv.AddItem(PlayerInventory.Crop_Radish, GrantCropRadishCount);
            inv.AddItem(PlayerInventory.Fish_Common, GrantFishCommonCount);
            inv.AddItem(RecipeCatalog.MonsterMeatItem("보통 육류", "토끼고기"), GrantRabbitMeatCount);

            // [약초 지급] 약초=약물 크래프트 용, 요리 제외 — 연금술대 소비처(P4에서 배선).
            inv.AddItem(PlayerInventory.Herb_Red, GrantHerbRedCount);
            inv.AddItem(PlayerInventory.Herb_Yakcho, GrantHerbYakchoCount);

            // [골드지급] PlayerStats는 EnsureCombatComponents가 이미 Ensure — 인스턴스 취득 후 AddGold.
            //   Test_10 골드 시드 선례(TestTerritoryCombatSetup AddGold(source 태그 동반)) 동일 경로.
            PlayerStats stats = PlayerStats.Instance ?? Object.FindAnyObjectByType<PlayerStats>();
            if (stats != null)
                stats.AddGold(PlaytestSeedGold, PlaytestSeedGoldSource);
            else
                Debug.LogWarning("[PlayerCastleInteriorPlaytest] PlayerStats 부재 — 골드 시드 스킵");

            _constructionMaterialsGranted = true;
            Debug.Log($"[PlayerCastleInteriorPlaytest] 건설 자재 지급 — 나무 {GrantWoodAmount}/돌 {GrantStoneAmount}/철 {GrantIronAmount}/가죽 {GrantLeatherAmount}/수정 {GrantCrystalAmount} + 골드 {PlaytestSeedGold}G + 식재료 사과 {GrantFoodAppleCount}/당근 {GrantCropCarrotCount}/옥수수 {GrantCropCornCount}/호박 {GrantCropPumpkinCount}/무 {GrantCropRadishCount}/붕어 {GrantFishCommonCount}/토끼고기 {GrantRabbitMeatCount} + 약초 치유초 {GrantHerbRedCount}/약초 {GrantHerbYakchoCount}(1회성)");
        }

        /// <summary>
        /// [연습더미] 실내 공격 연습 대상 — 기존 훈련용 IDamageable 전무(Assets 전수 조사 실측)라
        /// 최소 코드빌트 더미(CombatTrainingDummy: 기둥 프리미티브 + Collider + IDamageable) 2기.
        /// 아군 병사만 스폰되던 본 씬에서 PlayerCombat 좌클릭 공격(자동조준/근접 스윕 폴백)의
        /// 소비처를 공급한다. 씬에 더미 잔존 시 재스폰 스킵(중복 가드).
        /// </summary>
        private static void SpawnTrainingDummies(GameObject room)
        {
#if UNITY_2022_2_OR_NEWER
            if (Object.FindAnyObjectByType<CombatTrainingDummy>() != null) return;
#else
            if (Object.FindObjectOfType<CombatTrainingDummy>() != null) return;
#endif
            // room 원점 = 실내 바닥 기준(TerritoryBuilder.SpawnInteriorAlliedGuards 실측 동일 기준).
            // 플레이어 스폰(원점 근방)에서 전방 4~6m — 근접 스윕 폴백(2.5m)과 자동조준(15m) 사거리 내.
            Vector3 roomBase = room != null ? room.transform.position : Vector3.zero;
            CombatTrainingDummy.Create(roomBase + new Vector3(2.5f, 0f, 1f));
            CombatTrainingDummy.Create(roomBase + new Vector3(5f, 0f, 2f));
            Debug.Log("[PlayerCastleInteriorPlaytest] 공격 연습 더미 2기 스폰(CombatTrainingDummy)");
        }

        /// <summary>
        /// [2026-10-10 P1] 씬 내 모든 Directional Light 소등(intensity 0 + 섀도우 None).
        /// IndoorScene의 7차 직사광 소등 계약과 동일 — 천장이 없는 플레이테스트 씬에서
        /// 태양이 실내를 직사해 암전 무드와 그림자 디더링 계약을 무력화하는 것을 방지.
        /// 런타임 코드 기반이므로 씬을 복제/재생성해도 유지된다.
        /// </summary>
        public static void NeutralizeSceneSunlights()
        {
#if UNITY_2022_2_OR_NEWER
            var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
#else
            var lights = Object.FindObjectsOfType<Light>();
#endif
            int count = 0;
            foreach (var light in lights)
            {
                if (light == null || light.type != LightType.Directional) continue;
                light.intensity = 0f;
                light.shadows = LightShadows.None;
                count++;
            }
            if (count > 0)
                Debug.Log($"[PlayerCastleInteriorPlaytest] 직사광 소등 완료 — Directional Light {count}개(intensity 0, 섀도우 None).");
        }

        private static GameObject EnsureTestPlayer()
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                if (player.GetComponent<CharacterController>() == null)
                    ConfigureController(player.AddComponent<CharacterController>());
                // [이동통일 B1] 단순 WASD 전용 컨트롤러 폐기 — Test_10 계약 PlayerMovement로 통일
                //   (점프/구르기/더블탭 달리기/커서 조준/휠 줌/E·F 상호작용/넉백 구독 승계).
                if (player.GetComponent<PlayerMovement>() == null)
                    player.AddComponent<PlayerMovement>();
                // [이동통일 B3] 구 컨트롤러 발지 클램프 승계 — 성 외부 이탈 방지(벽 콜라이더 부재 씬).
                if (player.GetComponent<IndoorPlayBoundsClamp>() == null)
                    player.AddComponent<IndoorPlayBoundsClamp>();
                if (PlayerInventory.Instance == null && player.GetComponent<PlayerInventory>() == null)
                    player.AddComponent<PlayerInventory>();
                EnsureCombatComponents(player);   // [전투부트] 공격/피격/스탯/은신 소비처 보장
                return player;
            }

            player = new GameObject("PlayerCastleTestPlayer") { tag = "Player" };
            player.transform.position = new Vector3(0f, 0f, -3f);
            ConfigureController(player.AddComponent<CharacterController>());

            // [51차 사용자 확정 — 키 1.8m 전 씬 통일] 이 씬 플레이어 비주얼 = 휴머노이드 FBX(Player_Rigged_Heat —
            //   Humanoid avatar 보유로 애니도 작동)를 **SoldierTargetHeight(1.8m)로 정규화** →
            //   병사-플레이어 키 완전 동일(1.8m). 캡슐은 폴백(FBX 부재 시 — 본래 ~1.8m라 무변경).
            GameObject visual;
            var playerFbx = Resources.Load<GameObject>("Models/UserProvided/fbx/Player_Rigged_Heat");
            if (playerFbx != null)
            {
                visual = Object.Instantiate(playerFbx);
                visual.name = "PlayerModel";
                visual.transform.SetParent(player.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;
                TerritoryBuilder.NormalizeSoldierHeight(visual, TerritoryBuilder.SoldierTargetHeight, skinnedLocalBounds: false);   // [54차] 플레이어 모델 = 월드 bounds 측정
                // 플레이어 무기/장비 시스템과 동일하게 필요한 애니 부트 — TestPlayerAnimatorBoot가 있으면 위임, 없으면 최소 구성.
                if (visual.GetComponent<Animator>() == null)
                    visual.AddComponent<Animator>();
            }
            else
            {
                visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                visual.name = "PlayerTestCapsule";
                visual.transform.SetParent(player.transform, false);
                visual.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                visual.transform.localScale = new Vector3(0.35f, 0.5f, 0.35f);
                Collider visualCollider = visual.GetComponent<Collider>();
                if (visualCollider != null)
                    Destroy(visualCollider);
            }

            // [이동통일 B1] PlayerMovement — RequireComponent(CharacterController) 자동 부착,
            //   위 ConfigureController 계수(height 1.8/radius 0.35/center 0.9/stepOffset 0.3/skin 0.08) 유지 이식.
            player.AddComponent<PlayerMovement>();
            // [이동통일 B3] 구 컨트롤러 발지 클램프 승계 — 성 외부 이탈 방지(벽 콜라이더 부재 씬).
            if (player.GetComponent<IndoorPlayBoundsClamp>() == null)
                player.AddComponent<IndoorPlayBoundsClamp>();
            if (PlayerInventory.Instance == null)
                player.AddComponent<PlayerInventory>();
            EnsureCombatComponents(player);   // [전투부트] 공격/피격/스탯/은신 소비처 보장
            return player;
        }

        private static void ConfigureController(CharacterController controller)
        {
            controller.height = 1.8f;
            controller.radius = 0.35f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.stepOffset = 0.3f;
            controller.skinWidth = 0.08f;
        }

        private static void EnsureCamera()
        {
            GameObject cameraObject = GameObject.FindGameObjectWithTag("MainCamera");
            if (cameraObject == null)
            {
                cameraObject = new GameObject("PlayerCastleTestCamera");
                cameraObject.tag = "MainCamera";
            }
            else
            {
                cameraObject.tag = "MainCamera";
            }

            Camera camera = cameraObject.GetComponent<Camera>();
            if (camera == null)
                camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            // [카메라통일] 직교 폐기 → Test_10식 원근(PM 오빗 57° 단일 기록자 계약).
            camera.orthographic = false;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 500f;   // farClip 500 계약 통일(Test_10 선례 — 기존 100 상향)

            // [카메라통일] 잔존 IndoorCameraFollow 제거 — PM 원근 단일 기록자(투어 DDOL 카메라 재사용 대비).
            var staleFollow = cameraObject.GetComponent<IndoorCameraFollow>();
            if (staleFollow != null) Destroy(staleFollow);
            if (cameraObject.GetComponent<AudioListener>() == null && Object.FindAnyObjectByType<AudioListener>() == null)
                cameraObject.AddComponent<AudioListener>();
        }
    }
}
