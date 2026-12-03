using System.Collections.Generic;
using UnityEngine;
using ProjectName.Core;
using ProjectName.Core.Data;

namespace ProjectName.Systems
{
    /// <summary>
    /// [247차] Test_24_TerritoryProduction 전용 부트 — 배치 병사 생산 검증 씬.
    ///
    /// 목적(사용자 승인안): 배치 병사가 실제로 일해서 수확물을 소속 영지 저장고에 넣는지 검증.
    ///  ①플레이어 소속 영지(East_01) 동일 구성 부팅(TestTerritoryCombatSetup.SetupMyTerritory 선례)
    ///  ②저장고 1개 선건설 — WarehouseSystem.MarkWarehouseBuilt("East_01") [122차 배치 게이트 해소]
    ///    + 실물 저장고(박스+TerritoryWarehouse) 배치 → 근접 E키로 창고 창(WarehouseWindowUTK) 열림
    ///  ③병사 6명 스폰 + 역할 고정 배정(GuardTaskSystem.AssignTask — SoldierManagementUTK 동일 API):
    ///    벌목→Mine(Wood 노드 옆 스폰), 채굴→Mine(Stone), 채광→Mine(IronOre), 농경→Farm, 특사→Envoy, 사냥→Hunt
    ///  ④하루 스킵 토글 — TestTerritoryProduction247PanelUTK(UI 어셈, 리플렉션 부착)
    ///  ⑤검증 장치 — TestTerritoryProduction247Probe(Application.logMessageReceived 실측 수집)
    ///
    /// 역할 매핑 근거(소스 실측): GuardTaskSystem.BuildDailyJobs는 Gather/Hunt/Mine만 일일 원정 편성
    ///   (Farm/Envoy는 실시간 루틴 — 저장고 적립 경로 제외). ResourceNode(Wood/Stone/IronOre)는
    ///   Mine 역할만 대상(FindNearestResourceNode)이므로 벌목=Mine(Wood)이 코드상 유일 정합 경로.
    /// </summary>
    public sealed class TestTerritoryProductionSetup : MonoBehaviour
    {
        public const string TestSceneName = "Test_24_TerritoryProduction";
        public const string TerritoryKey = "East_01";

        // 역할 이름 상수 — 테스트 핀(소스핀)과 공유
        public const string RoleNameLumber = "벌목병";
        public const string RoleNameMinerStone = "채굴병";
        public const string RoleNameMinerIron = "채광병";
        public const string RoleNameFarmer = "농경병";
        public const string RoleNameEnvoy = "특사";
        public const string RoleNameHunter = "사냥꾼";

        [Header("배치 좌표 — [247차] 동일 구성(성/병사/노드/밭)")]
        [SerializeField] private Vector3 _myTerritoryPos = new Vector3(0f, 0f, 30f);
        [SerializeField] private Vector3 _enemyTerritoryPos = new Vector3(0f, 0f, -45f);
        [SerializeField] private Vector3 _warehousePos = new Vector3(5f, 0f, 22f);
        [SerializeField] private Vector3 _farmPos = new Vector3(-2f, 0f, 20f);
        [SerializeField] private Vector3 _woodNodePos = new Vector3(-12f, 0f, 27f);
        [SerializeField] private Vector3 _stoneNodePos = new Vector3(2f, 0f, 40f);
        [SerializeField] private Vector3 _ironNodePos = new Vector3(12f, 0f, 27f);
        [SerializeField] private Vector3 _monsterPos = new Vector3(20f, 0f, 33f);

        private bool _previousBuildPaused;
        private bool _owned;

        // ── [247차] 역할 배정 로그 대조용 — 핀 테스트가 읽는 매핑 표 ──
        private readonly List<KeyValuePair<string, GuardTaskSystem.GuardTask>> _assignedRoles =
            new List<KeyValuePair<string, GuardTaskSystem.GuardTask>>();

        private void Awake()
        {
            // 씬 게이트 — 다른 씬에서 붙어도 무동작(IndoorWarTestSetup 선례)
            if (gameObject.scene.name != TestSceneName) return;
            _owned = true;

            // Test_24 경량화 — GameManager.Start가 TerritoryBuilder를 붙여 82개 영지 성 GLB를 빌드하는 것을 차단
            // (IndoorWarTestSetup 선례 — 병사 스폰 경로 SpawnDeployedGuard/CreateGuard는 BuildPaused를 검사하지 않음)
            _previousBuildPaused = TerritoryBuilder.BuildPaused;
            TerritoryBuilder.BuildPaused = true;

            // [247차] 몬스터 분열/레벨 스케일 차단 — 사냥 대상 HP 예측 가능 유지(Test_10 선례)
            MonsterSkillSystem.SlimeSplitEnabled = false;
            MonsterLevelManager.LevelScalingEnabled = false;

            EnsureSystems();          // GameManager/병사·농사·채집/TimeManager/GuardManager/급료 매니저
            SetupCamera();            // SetupPlayer보다 선행 — PlayerMovement.Awake 취득 체인([214차 P2] 선례)
            SetupPlayer();
            SetupGround();
            SetupLight();
            EnsureEventSystem();
            SetupTerritories();       // ① 플레이어 소속 영지 동일 구성(+적 영지 — 특사 잠입 대상)
            SetupWarehouse();         // ② 저장고 선건설 + 실물 저장고
            SetupFarm();              // 농경 대상 밭(FarmPlot)
            SetupResourceNodes();     // 벌목/채굴/채광 대상 ResourceNode 3종
            SpawnMonster();           // 사냥 대상 몬스터
            SpawnSixGuardsAndAssign(); // ③ 병사 6명 + 역할 고정 배정
            SetupUtkAndPanel();       // ④ UTK 부트 + 테스트 패널(UI 어셈 리플렉션 부착)
            EnsureProbe();            // ⑤ RT프로브 — 수확 집계/적립 지점 실측 수집
        }

        private void OnDestroy()
        {
            if (!_owned) return;
            TerritoryBuilder.BuildPaused = _previousBuildPaused;
        }

        // ================================================================
        // 시스템 부트 보장 — TestTerritoryCombatSetup.EnsureGameManager 축소 미러(신규 코드만 추가)
        // ================================================================
        private void EnsureSystems()
        {
            try
            {
                GameObject gm = GameManager.Instance != null ? GameManager.Instance.gameObject : new GameObject("GameManager");
                if (GameManager.Instance == null)
                {
                    gm.AddComponent<GameManager>();
                    gm.AddComponent<BuffManager>();
                    gm.AddComponent<MonsterLevelManager>();
                    gm.AddComponent<MonsterAggroSystem>();
                    gm.AddComponent<MonsterSkillSystem>();
                }
                if (FindAnyObjectByType<GuardHostilitySystem>(FindObjectsInactive.Include) == null)
                    gm.AddComponent<GuardHostilitySystem>();
                if (FindAnyObjectByType<EquipmentManager>(FindObjectsInactive.Include) == null)
                    gm.AddComponent<EquipmentManager>();
                if (FindAnyObjectByType<ArmorVisualAttachSystem>(FindObjectsInactive.Include) == null)
                    gm.AddComponent<ArmorVisualAttachSystem>();
                if (FindAnyObjectByType<GuardVisualAttachSystem>(FindObjectsInactive.Include) == null)
                    gm.AddComponent<GuardVisualAttachSystem>();

                ContextCommandRouter.Ensure(gm);   // RTS 명령 라우터(병사 명령 파이프 — SetCommandTarget 경로)
                FarmingSystem.Ensure(gm);          // 농사 시스템(레거시 밭 — 무해 보장)
                GatheringSystem.Ensure(gm);        // 채집 시스템(약초 리스폰 판정 — CanGather 조회용)
                GuardTaskSystem.Ensure(gm);        // 병사 역할/일일 원정 사이클 — [247차] 검증 주체
                if (FarmingManager.Instance == null)
                    new GameObject("FarmingManager").AddComponent<FarmingManager>();   // FarmPlot 밭 소유 검증 경로 — [247차] FarmingManager 사용법 주석의 부트 패턴(실측: GetOrCreate 부재, Instance 싱글턴만 존재 — CS0117 수리)

                if (GuardManager.Instance == null)
                    new GameObject("GuardManager").AddComponent<GuardManager>();

                TimeManager.GetOrCreate();         // 하루 진행 경로(OnDayStart 발화 주체)

                // 급료 매니저 — OnDayStart 구독자(하루 스킵 시 부작용도 정상 발화되는 진짜 경로 검증용)
                if (FindAnyObjectByType<GuardSalaryManager>(FindObjectsInactive.Include) == null)
                    gm.AddComponent<GuardSalaryManager>();

                Debug.Log("[247차][Setup] ✅ 시스템 부트 보장 완료 — GameManager/병사/농사/채집/TimeManager/GuardManager/급료");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[247차][Setup] 시스템 부트 실패: {e.Message}\n{e.StackTrace}");
            }
        }

        // ================================================================
        // 카메라/플레이어/지형/조명/이벤트 — TestTerritoryCombatSetup 동일 계약 축소 미러
        // ================================================================
        private void SetupCamera()
        {
            try
            {
                GameObject camGO = GameObject.FindGameObjectWithTag("MainCamera");
                if (camGO == null)
                {
                    Camera existingCam = FindFirstObjectByType<Camera>(FindObjectsInactive.Include);
                    camGO = existingCam != null ? existingCam.gameObject : new GameObject("Main Camera");
                    camGO.tag = "MainCamera";
                }
                Camera cam = camGO.GetComponent<Camera>();
                if (cam == null) cam = camGO.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 500f;

                var tdcType = typeof(ProjectName.Systems.TopDownCameraController);
                if (camGO.GetComponent(tdcType) == null) camGO.AddComponent(tdcType);
                if (camGO.GetComponent<AudioListener>() == null) camGO.AddComponent<AudioListener>();
                PlayerMovement.RegisterFollowCamera(cam);   // [214차 P2] 조기 등록 선례 유지
                Debug.Log("[247차][Setup] ✅ 카메라 설정 완료");
            }
            catch (System.Exception e) { Debug.LogError($"[247차][Setup] 카메라 실패: {e.Message}"); }
        }

        private void SetupPlayer()
        {
            try
            {
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player == null) { player = new GameObject("Player"); player.tag = "Player"; }
                if (player.GetComponent<CharacterController>() == null)
                {
                    var cc = player.AddComponent<CharacterController>();
                    cc.height = 2f; cc.radius = 0.5f;
                }
                var pmType = typeof(ProjectName.Systems.PlayerMovement);
                if (player.GetComponent(pmType) == null) player.AddComponent(pmType);
                if (player.GetComponent<UnityEngine.InputSystem.PlayerInput>() == null)
                {
                    var pi = player.AddComponent<UnityEngine.InputSystem.PlayerInput>();
                    pi.defaultActionMap = "Player";
                    pi.notificationBehavior = UnityEngine.InputSystem.PlayerNotifications.InvokeUnityEvents;
                }
                if (player.GetComponent<PlayerCombat>() == null) player.AddComponent<PlayerCombat>();
                if (player.GetComponent<PlayerHealth>() == null) player.AddComponent<PlayerHealth>();
                if (player.GetComponent<PlayerStats>() == null) player.AddComponent<PlayerStats>();
                if (player.GetComponent<PlayerPlaceholder>() == null) player.AddComponent<PlayerPlaceholder>();
                if (player.GetComponent<PlayerInventory>() == null) player.AddComponent<PlayerInventory>();

                player.transform.position = new Vector3(0f, SurfaceY(0f, 0f) + 1.02f, 0f);
                Debug.Log($"[247차][Setup] ✅ Player 설정 완료 (pos={player.transform.position})");
            }
            catch (System.Exception e) { Debug.LogError($"[247차][Setup] 플레이어 실패: {e.Message}"); }
        }

        private void SetupGround()
        {
            if (GameObject.Find("Ground") != null) return;
            const int halfSize = 80;
            const int step = 2;
            int vertCount = halfSize * 2 / step + 1;
            var vertices = new Vector3[vertCount * vertCount];
            var triangles = new int[(vertCount - 1) * (vertCount - 1) * 6];
            int vi = 0;
            for (int zi = 0; zi < vertCount; zi++)
                for (int xi = 0; xi < vertCount; xi++)
                {
                    float x = -halfSize + xi * step;
                    float z = -halfSize + zi * step;
                    vertices[vi++] = new Vector3(x, SurfaceY(x, z), z);
                }
            int ti = 0;
            for (int zi = 0; zi < vertCount - 1; zi++)
                for (int xi = 0; xi < vertCount - 1; xi++)
                {
                    int tl = zi * vertCount + xi, tr = tl + 1, bl = tl + vertCount, br = bl + 1;
                    triangles[ti++] = tl; triangles[ti++] = bl; triangles[ti++] = tr;
                    triangles[ti++] = tr; triangles[ti++] = bl; triangles[ti++] = br;
                }
            var mesh = new Mesh { vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var ground = new GameObject("Ground");
            var mf = ground.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var renderer = ground.AddComponent<MeshRenderer>();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.color = new Color(0.2f, 0.5f, 0.2f, 1f);
            renderer.material = mat;
            var mc = ground.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            mc.convex = false;
            Debug.Log("[247차][Setup] ✅ 미니지형 생성 (GetHeightAt+1 계약)");
        }

        private void SetupLight()
        {
            if (FindAnyObjectByType<Light>() != null) return;
            var lightGO = new GameObject("Directional Light");
            var light = lightGO.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.transform.rotation = Quaternion.Euler(50, -30, 0);
            Debug.Log("[247차][Setup] ✅ Directional Light 생성");
        }

        private void EnsureEventSystem()
        {
            if (FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() != null) return;
            var esGO = new GameObject("EventSystem");
            esGO.AddComponent<UnityEngine.EventSystems.EventSystem>();
            esGO.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            Debug.Log("[247차][Setup] ✅ EventSystem 생성");
        }

        /// <summary>GetHeightAt 수식 표면(1+높이) — TestTerritoryCombatSetup.SurfaceY 동일 계약.</summary>
        private static float SurfaceY(float x, float z)
        {
            try { return 1f + TerrainGenerator.GetHeightAt(x, z, BiomeType.Plains, 42); }
            catch { return 1f; }
        }

        // ================================================================
        // ① 영지 — 플레이어 소속(East_01 PlayerOwned) + 적 영지(North_01 — 특사 잠입 대상)
        // ================================================================
        private void SetupTerritories()
        {
            try
            {
                TerritoryDatabase.Instance.SetOwnership(NationType.East, 1, TerritoryOwnership.PlayerOwned);
                TerritoryDatabase.Instance.SetOwnership(NationType.North, 1, TerritoryOwnership.LordOwned);

                BuildCastleVisual("Territory_My_PlayerOwned", _myTerritoryPos, new Color(0.25f, 0.4f, 0.85f, 1f));
                BuildCastleVisual("Territory_Enemy_LordOwned", _enemyTerritoryPos, new Color(0.85f, 0.3f, 0.3f, 1f));

                Debug.Log($"[247차][Setup] ✅ 영지 시딩 — {TerritoryKey} PlayerOwned(내 영지 동일 구성) / North_01 LordOwned(특사 대상)");
            }
            catch (System.Exception e) { Debug.LogError($"[247차][Setup] 영지 실패: {e.Message}"); }
        }

        private void BuildCastleVisual(string goName, Vector3 xzPos, Color color)
        {
            float cx = xzPos.x, cz = xzPos.z;
            float baseY = SurfaceY(cx, cz);
            var castle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            castle.name = goName;
            castle.transform.position = new Vector3(cx, baseY + 4f, cz);
            castle.transform.localScale = new Vector3(14f, 12f, 14f);
            var r = castle.GetComponent<MeshRenderer>();
            if (r != null)
            {
                var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.color = color;
                r.material = mat;
            }
            var col = castle.GetComponent<Collider>();
            if (col != null) Destroy(col);   // Raycast 히트 대상 제외(선례 계약)
        }

        // ================================================================
        // ② 저장고 선건설 — 배치 게이트([122차]) 해소 + 실물 저장고(창고 창 연동)
        // ================================================================
        private void SetupWarehouse()
        {
            try
            {
                var ws = WarehouseSystem.GetOrCreate();
                WarehouseSystem.MarkWarehouseBuilt(TerritoryKey);   // [122차 R2] 병사 배치 선행 게이트 — 선건설로 해소
                bool gateOpen = WarehouseSystem.HasWarehouse(TerritoryKey);
                Debug.Log($"[247차][Setup] ✅ 저장고 선건설 — MarkWarehouseBuilt({TerritoryKey}) → HasWarehouse={gateOpen} (배치 게이트 통과)");

                // 실물 저장고 — 박스 + TerritoryWarehouse(UI 어셈, 리플렉션 부착 — PlayerCastleInteriorBuilder 선례).
                //   근접 E키로 창고 창(WarehouseWindowUTK)이 열려 품목 증가를 눈으로 확인할 수 있다.
                Vector3 pos = new Vector3(_warehousePos.x, SurfaceY(_warehousePos.x, _warehousePos.z) + 0.5f, _warehousePos.z);
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = "TerritoryWarehouse_East_01";
                box.transform.position = pos;
                box.transform.localScale = new Vector3(1.6f, 1.2f, 1.6f);
                var br = box.GetComponent<MeshRenderer>();
                if (br != null)
                {
                    var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    mat.color = new Color(0.55f, 0.4f, 0.2f, 1f);
                    br.material = mat;
                }
                var uiAsm = System.Reflection.Assembly.Load("ProjectName.UI");
                var twType = uiAsm.GetType("ProjectName.UI.TerritoryWarehouse");
                if (twType != null)
                {
                    var tw = box.AddComponent(twType);
                    var cfg = twType.GetMethod("Configure");
                    cfg?.Invoke(tw, new object[] { TerritoryKey, 20, null });
                    Debug.Log($"[247차][Setup] ✅ 실물 저장고 배치 — TerritoryWarehouse.Configure({TerritoryKey}) @({pos.x:F0},{pos.z:F0}) 근접 E키 → 창고 창");
                }
                else
                {
                    Debug.LogWarning("[247차][Setup] ⚠️ TerritoryWarehouse 타입 미발견 — 실물 저장고 부착 생략(창고 창은 테스트 패널 버튼으로 열기)");
                }
            }
            catch (System.Exception e) { Debug.LogError($"[247차][Setup] 저장고 실패: {e.Message}"); }
        }

        // ================================================================
        // 농경 밭 — FarmPlot 2x2(East_01 소유 — FarmingManager.SpawnPlots 기존 경로)
        // ================================================================
        private void SetupFarm()
        {
            try
            {
                Vector3 center = new Vector3(_farmPos.x, SurfaceY(_farmPos.x, _farmPos.z) + 0.1f, _farmPos.z);
                var plots = FarmingManager.Instance.SpawnPlots(NationType.East, 1, center,
                    rows: 2, cols: 2, spacing: 2.5f, HerbPickup.HerbType.Red, 1);
                Debug.Log($"[247차][Setup] ✅ 농장 {plots.Count}칸 배치 ({TerritoryKey}, center={center}) — 농경병 대상");
            }
            catch (System.Exception e) { Debug.LogError($"[247차][Setup] 농장 실패: {e.Message}"); }
        }

        // ================================================================
        // 자원 노드 — Wood/Stone/IronOre 3종(SetupMiningNode 선례 복제 — 프리미티브 큐브)
        // ================================================================
        private void SetupResourceNodes()
        {
            SetupMiningNode247("ResourceNode_Wood", _woodNodePos, ResourceNode.ResourceType.Wood, new Color(0.45f, 0.3f, 0.15f, 1f));
            SetupMiningNode247("ResourceNode_Stone", _stoneNodePos, ResourceNode.ResourceType.Stone, new Color(0.6f, 0.6f, 0.62f, 1f));
            SetupMiningNode247("ResourceNode_IronOre", _ironNodePos, ResourceNode.ResourceType.IronOre, new Color(0.8f, 0.35f, 0.1f, 1f));
            Debug.Log("[247차][Setup] ✅ 자원 노드 3종 배치 — Wood/Stone/IronOre (10m 이격 — 노드별 최근접 매칭 보장)");
        }

        private void SetupMiningNode247(string goName, Vector3 xzPos, ResourceNode.ResourceType nodeType, Color color)
        {
            try
            {
                // 프리미티브 Cube — Renderer+BoxCollider 동봉(ResourceNode.Awake GetComponent 캐시 요건 충족, 선례 계약)
                Vector3 pos = new Vector3(xzPos.x, SurfaceY(xzPos.x, xzPos.z) + 0.3f, xzPos.z);
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = goName;
                go.transform.position = pos;
                go.transform.localScale = new Vector3(0.6f, 0.6f, 0.6f);
                var r = go.GetComponent<Renderer>();
                if (r != null)
                {
                    var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    mat.color = color;
                    r.material = mat;
                }
                if (go.GetComponent<Collider>() == null) go.AddComponent<BoxCollider>();
                var node = go.AddComponent<ResourceNode>();
                node.ConfigureResourceType(nodeType);   // [34차] 공개 세터 — 파생상태(_isWood) 동시 설정
                Debug.Log($"[247차][Setup] ⛏️ {goName} 배치 (type={nodeType}, pos={pos})");
            }
            catch (System.Exception e) { Debug.LogError($"[247차][Setup] 노드 {goName} 실패: {e.Message}"); }
        }

        // ================================================================
        // 사냥 대상 몬스터 — TestTerritoryCombatSetup.SpawnMonster 축소 미러
        // ================================================================
        private void SpawnMonster()
        {
            try
            {
                MonsterDef def = MonsterDatabase.Get("slime");
                if (def == null)
                    def = new MonsterDef("slime", "slime", MonsterTier.Intermediate, 20f, 5, 4f, Color.white);

                Vector3 pos = new Vector3(_monsterPos.x, SurfaceY(_monsterPos.x, _monsterPos.z) + 1f, _monsterPos.z);
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.transform.position = pos;
                go.transform.localScale = Vector3.one * 1.5f;
                var r = go.GetComponent<Renderer>();
                if (r != null)
                {
                    var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    mat.color = Color.yellow;
                    r.material = mat;
                }
                go.name = "Monster_slime";
                go.tag = "Monster";
                var ai = go.AddComponent<AnimalAI>();
                ai.SetMonsterId("slime");
                var rb = go.AddComponent<Rigidbody>();
                rb.useGravity = true;
                rb.mass = 1f;
                Debug.Log($"[247차][Setup] ✅ 사냥 대상 몬스터 배치 — {go.name} @({pos.x:F0},{pos.z:F0})");
            }
            catch (System.Exception e) { Debug.LogError($"[247차][Setup] 몬스터 실패: {e.Message}"); }
        }

        // ================================================================
        // ③ 병사 6명 스폰 + 역할 고정 배정
        // ================================================================
        /// <summary>
        /// 역할 매핑(소스 실측 근거 — GuardTaskSystem.BuildDailyJobs/ExpeditionWorker 실측):
        ///  벌목 → Mine(Wood) : ResourceNode(Wood/Stone/IronOre) 채굴은 GuardTask.Mine 유일 경로
        ///    (RunRoleRoutine에 Wood 전용 역할 부재 — 벌목=Mine(Wood 노드)가 코드상 유일 정합).
        ///    FindNearestResourceNode는 '가장 가까운' 노드 선택이라 각 채광역할 병사를 자기 노드 옆 1.5m에
        ///    스폰해 노드 매칭을 결정론화한다(다른 노드는 10m 이격).
        ///  농경 → Farm   : 실시간 루틴(RoutineFarm) — 일일 원정/저장고 적립 경로 아님(설계상).
        ///  특사 → Envoy  : 실시간 루틴(RoutineEnvoy/SpySystem.SendSpy) — 저장고 적립 경로 아님(설계상).
        ///  사냥 → Hunt   : 일일 원정(토끼고기 확률 전리품 → 저장고 적립).
        /// </summary>
        private void SpawnSixGuardsAndAssign()
        {
            try
            {
                var gts = GuardTaskSystem.Instance != null ? GuardTaskSystem.Instance : GuardTaskSystem.Ensure();
                if (gts == null || GuardManager.Instance == null)
                {
                    Debug.LogError("[247차][Setup] GuardTaskSystem/GuardManager 부재 — 병사 배정 스킵");
                    return;
                }

                SpawnAndAssign(RoleNameLumber, new Vector3(_woodNodePos.x + 1.5f, 0f, _woodNodePos.z), GuardTaskSystem.GuardTask.Mine);
                SpawnAndAssign(RoleNameMinerStone, new Vector3(_stoneNodePos.x - 1.5f, 0f, _stoneNodePos.z), GuardTaskSystem.GuardTask.Mine);
                SpawnAndAssign(RoleNameMinerIron, new Vector3(_ironNodePos.x + 1.5f, 0f, _ironNodePos.z), GuardTaskSystem.GuardTask.Mine);
                SpawnAndAssign(RoleNameFarmer, new Vector3(_farmPos.x + 4f, 0f, _farmPos.z + 2f), GuardTaskSystem.GuardTask.Farm);
                SpawnAndAssign(RoleNameEnvoy, new Vector3(_myTerritoryPos.x, 0f, _myTerritoryPos.z - 8f), GuardTaskSystem.GuardTask.Envoy);
                SpawnAndAssign(RoleNameHunter, new Vector3(_monsterPos.x - 3f, 0f, _monsterPos.z - 2f), GuardTaskSystem.GuardTask.Hunt);

                // 매핑 요약 로그 — QA가 역할 배정 6건을 한 줄에 확인
                var sb = new System.Text.StringBuilder("[247차][Setup] ✅ 6역할 고정 배정 완료 — ");
                foreach (var kv in _assignedRoles)
                    sb.Append($"{kv.Key}={kv.Value} ");
                sb.Append("(벌목/채굴/채광=Mine, 농경=Farm, 특사=Envoy, 사냥=Hunt)");
                Debug.Log(sb.ToString());
            }
            catch (System.Exception e) { Debug.LogError($"[247차][Setup] 병사 배정 실패: {e.Message}"); }
        }

        private void SpawnAndAssign(string guardName, Vector3 xzPos, GuardTaskSystem.GuardTask task)
        {
            Vector3 pos = new Vector3(xzPos.x, xzPos.y + 1f, xzPos.z);
            GameObject go = TerritoryBuilder.SpawnDeployedGuard($"Guard247_{guardName}", 10, NationType.East, pos);
            if (go == null)
            {
                Debug.LogWarning($"[247차][Setup] {guardName} 스폰 실패");
                return;
            }
            var guard = go.GetComponent<GuardPlaceholder>();
            if (guard == null)
            {
                Debug.LogWarning($"[247차][Setup] {guardName} GuardPlaceholder 부재");
                return;
            }
            guard.SetGuardInfo(guardName, 10, NationType.East);
            guard.SetRecruited(true);
            GuardManager.Instance.RegisterGuard(new TerritoryId(NationType.East, 1), guard);   // 소속 영지 등록 → ResolveGuardTerritory 경로
            GuardTaskSystem.Instance.AssignTask(guard, task);   // SoldierManagementUTK:580 동일 배정 API
            _assignedRoles.Add(new KeyValuePair<string, GuardTaskSystem.GuardTask>(guardName, task));
        }

        // ================================================================
        // ④ UTK 부트 + 테스트 패널(UI 어셈 리플렉션 — Systems→UI 역참조 금지 계약)
        // ================================================================
        private void SetupUtkAndPanel()
        {
            try
            {
                var uiAsm = System.Reflection.Assembly.Load("ProjectName.UI");
                if (uiAsm == null) { Debug.LogWarning("[247차][Setup] ⚠️ ProjectName.UI 미발견 — UTK 부트 생략"); return; }

                // UTK 루트/HUD/미니맵 자가부트 보장(TestTerritoryCombatSetup.SetupUITestArena 축소 선례)
                var transition = typeof(ProjectName.Core.UITransitionState);
                transition.GetField("DisableAllUi", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                    ?.SetValue(null, false);
                InvokeUtkStatic(uiAsm, "ProjectName.UI.Toolkit.UIToolkitBootstrap", "Ensure");
                InvokeUtkStatic(uiAsm, "ProjectName.UI.Toolkit.HUDUTK", "Ensure");
                InvokeUtkStatic(uiAsm, "ProjectName.UI.Toolkit.MinimapUTK", "Ensure");

                // 테스트 전용 패널 — 하루 스킵 토글 + 창고 열기 버튼
                var panelType = uiAsm.GetType("ProjectName.UI.Toolkit.TestTerritoryProduction247PanelUTK");
                if (panelType != null)
                {
                    gameObject.AddComponent(panelType);
                    Debug.Log("[247차][Setup] ✅ 하루 스킵 테스트 패널 부착 — 좌상단(테스트 전용, Figma 정합 대상 아님)");
                }
                else
                {
                    Debug.LogWarning("[247차][Setup] ⚠️ TestTerritoryProduction247PanelUTK 미발견 — 하루 스킵 토글 부재");
                }
            }
            catch (System.Exception e) { Debug.LogError($"[247차][Setup] UTK/패널 실패: {e.Message}"); }
        }

        private static void InvokeUtkStatic(System.Reflection.Assembly uiAsm, string typeName, string methodName)
        {
            var type = uiAsm.GetType(typeName);
            if (type == null) { Debug.LogWarning($"[247차][Setup] ⚠️ {typeName} 미발견 — {methodName} 생략"); return; }
            var mi = type.GetMethod(methodName,
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                null, System.Type.EmptyTypes, null);
            mi?.Invoke(null, null);
        }

        // ================================================================
        // ⑤ RT프로브 — 수확 집계/적립 지점 실측 수집 → TestOutput/probe247.log
        // ================================================================
        private void EnsureProbe()
        {
            try
            {
                if (FindAnyObjectByType<TestTerritoryProduction247Probe>(FindObjectsInactive.Include) != null) return;
                new GameObject("TestTerritoryProduction247Probe").AddComponent<TestTerritoryProduction247Probe>();
                Debug.Log("[247차][Setup] ✅ RT프로브 구동 — TestOutput/probe247.log (수확 집계/적립 실측 수집)");
            }
            catch (System.Exception e) { Debug.LogError($"[247차][Setup] 프로브 실패: {e.Message}"); }
        }
    }
}
