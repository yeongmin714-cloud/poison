using UnityEngine;
using ProjectName.Core.Data;
#pragma warning disable 0414

namespace ProjectName.Core
{
    /// <summary>
    /// Base game manager — entry point for game initialization.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        /// <summary>C20-01: Current game difficulty level (0=Easy, 1=Normal, 2=Hard).</summary>
        public static int CurrentDifficulty { get; set; } = 0;
        public static GameManager Instance { get; private set; }

        [SerializeField] private bool _debugMode = false;

        private void Awake()
        {
            // === 장면 전환 안전화: 다른 씬의 기존 인스턴스면 교체 ===
            if (Instance != null && Instance != this)
            {
                if (Instance.gameObject.scene != gameObject.scene)
                {
                    // 이전 씬 잔여 인스턴스 파괴
                    Destroy(Instance.gameObject);
                }
                else
                {
                    Destroy(gameObject);
                    return;
                }
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            Application.targetFrameRate = 60;

            // [TEST27-68차] 파괴자 추적 — 공유 GO가 플레이 중 파괴되면 그 위의 시스템(GSM/ArmorVisual 등)의
            // 구독·Update가 함께 죽는다(66~67차 실측: ArmorVisual 수신 0건, [RTS] 로그 0건).
            // OnDestroy 스택트레이스로 파괴 경로를 확정한다.
            if (Application.isPlaying)
            {
                Debug.Log($"[GameManager] DontDestroyOnLoad 완료 — 파괴 시 OnDestroy 스택트레이스가 기록됨");
            }
#if UNITY_EDITOR
            // Editor 전용 디버그/테스트 컴포넌트 (Play 모드에서도 데이터 검증용)
            gameObject.AddComponent<HerbTester>();
            gameObject.AddComponent<ComboTester>();
            gameObject.AddComponent<CookingTester>();
            gameObject.AddComponent<DishTester>();
#endif
            gameObject.AddComponent<BuffManager>();
        }

        /// <summary>
        /// 강제 인스턴스 리셋 (씬 전환 시 안전하게 재초기화용)
        /// </summary>
        public static void ResetInstance()
        {
            if (Instance != null)
            {
                DestroyImmediate(Instance.gameObject);
                Instance = null;
            }
        }

        private void Start()
        {
            if (_debugMode)
                Debug.Log("[GameManager] Game initialized in debug mode");
            else
                Debug.Log("[GameManager] Game initialized");
            InitializeSystems();
            EnsureTerritoryManager();
        }

        private void Update()
        {
            // 🌅 엔딩 조건 체크 (모든 영지 점령 시)
            if (!_debugMode)
            {
                var endingMgr = System.Type.GetType("ProjectName.Systems.GameEndingManager");
                if (endingMgr != null)
                {
                    var instanceProp = endingMgr.GetProperty("Instance",
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    var instance = instanceProp?.GetValue(null);
                    if (instance != null)
                    {
                        var checkMethod = endingMgr.GetMethod("CheckEndingCondition",
                            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                        checkMethod?.Invoke(instance, null);
                    }
                }
            }
        }

        private void EnsureTerritoryManager()
        {
            // Use reflection to access Systems types (avoid circular reference)
            var tmType = System.Type.GetType("ProjectName.Systems.TerritoryManager");
            if (tmType == null)
                tmType = FindTypeInAssemblies("TerritoryManager");

            var instanceField = tmType?.GetField("Instance",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            var instance = instanceField?.GetValue(null);

            if (instance == null && tmType != null)
            {
                var go = new GameObject("TerritoryManager");
                go.AddComponent(tmType);

                var tbType = System.Type.GetType("ProjectName.Systems.TerritoryBuilder");
                if (tbType == null)
                    tbType = FindTypeInAssemblies("TerritoryBuilder");
                if (tbType != null)
                    go.AddComponent(tbType);

                Debug.Log("[GameManager] TerritoryManager 자동 생성됨");
            }

            // === TerritoryBuilder 보장 ===
            // 씬에 TerritoryManager 오브젝트가 이미 존재(Instance 설정)했더라도,
            // TerritoryBuilder가 없으면 빌더를 추가해 영지 자동 생성(BuildAllTerritories)이 동작하게 한다.
            // (기존 instance==null 블록과는 별개의 추가 블록 — 기존 동작 파괴 없음)
            if (tmType != null)
            {
                var tbType2 = System.Type.GetType("ProjectName.Systems.TerritoryBuilder");
                if (tbType2 == null)
                    tbType2 = FindTypeInAssemblies("TerritoryBuilder");

                if (tbType2 != null && UnityEngine.Object.FindAnyObjectByType(tbType2) == null)
                {
                    // 기존 TerritoryManager GO (없으면 새로 생성)
                    var mgrGo = GameObject.Find("TerritoryManager");
                    if (mgrGo == null)
                        mgrGo = new GameObject("TerritoryManager");
                    mgrGo.AddComponent(tbType2);
                    Debug.Log("[GameManager] TerritoryBuilder 추가됨");
                }
            }
        }

        private static System.Type FindTypeInAssemblies(string typeName)
        {
            foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = asm.GetType(typeName);
                if (type != null) return type;
                type = asm.GetType("ProjectName.Systems." + typeName);
                if (type != null) return type;
            }
            return null;
        }

        private void InitializeSystems()
        {
            // ========================================================
            // 🔴 REQUIRED SYSTEMS (no DontDestroyOnLoad, no lazy-create)
            // ========================================================

            // 1. EventSystem — Unity UI input handling (StandaloneInputModule + EventSystem)
            CreateEventSystemIfMissing();

            // 2. TimeManager + DayNightCycle — day/night cycle with moon light
            CreateTimeAndDayNightCycleIfMissing();

            // 3. GuardManager — soldier management
            CreateSystemIfMissing("GuardManager");

            // 4. TerritoryBattleManager — territory battle state
            CreateSystemIfMissing("TerritoryBattleManager");

            // 5. TutorialGuideSystem — tutorial guides
            CreateSystemIfMissing("TutorialGuideSystem");

            // ========================================================
            // 🟠 DONT DESTROY ON LOAD SYSTEMS (first-time create)
            // ========================================================

            // 6. SoundManager (Core)
            CreateSystemIfMissing("SoundManager");

            // 7. SaveManager
            CreateSystemIfMissing("SaveManager");

            // 8. AchievementSystem (UI)
            CreateSystemIfMissing("AchievementSystem");

            // 9. ControllerSupport
            CreateSystemIfMissing("ControllerSupport");

            // 10. MercenaryManager
            CreateSystemIfMissing("MercenaryManager");

            // 10.5 EconomyAuditSystem (Phase O2 C-O2-01) — GoldChanged 구독, 금화 원장
            CreateSystemIfMissing("EconomyAuditSystem");

            // 10.6 NaturalRegenSystem (Phase O4 C-O4-01) — 16초 주기 플레이어 자연 재생
            CreateSystemIfMissing("NaturalRegenSystem");

            // 10.7 SeparationSystem (Phase O5 C-O5-01) — 정지 병사 군집 회피(밀어내기)
            CreateSystemIfMissing("SeparationSystem");
            // 10.8 ConstructionManager (Phase O8) — 성 영지 건설
            CreateSystemIfMissing("ConstructionManager");
            CreateSystemIfMissing("TitleManager");

            // 10.8 InstrumentPerformanceSystem (Phase O7) — B키 바드 연주 토글, 악기별 버프 소스
            CreateSystemIfMissing("InstrumentPerformanceSystem");

            // 10.11 NPCDialogueAdapter (Phase O9 C-O9-02) — LLM NPC 대사 어댑터(폴백/한도/큐)
            CreateSystemIfMissing("NPCDialogueAdapter");

            // 10.9 HungerSystem (Phase O10) — 허기 0~100, 자연재생 게이트/이속 페널티 소스
            CreateSystemIfMissing("HungerSystem");

            // 11. SettingsMenuUI (UI)
            CreateSystemIfMissing("SettingsMenuUI");

            // 12. EscMenuUI (UI)
            CreateSystemIfMissing("EscMenuUI");

            // 13. DeathScreenUI (UI)
            CreateSystemIfMissing("DeathScreenUI");

            // [273차 후속] 구식 uGUI 미니맵(MinimapUI — 온도/소음 게이지·날씨 아이콘 포함) 은퇴 — MinimapUTK(272차 리스킨) 단일 소스화, 이중 렌더 해소. GuardSquadHotbarUTK 은퇴 선례 준용.

            // 15. LoadingScreenUI + LoadingManager (same GameObject)
            CreateLoadingScreenSystemIfMissing();

            // 16. UIManager — UI window management (singleton with FindOrCreate fallback)
            CreateSystemIfMissing("UIManager");

            // 18. RevengeListIntegration — 복수명부 이벤트 구독 초기화 (정적 클래스, reflection)
            InitializeRevengeListIntegration();

            // 19. GameEndingManager — 엔딩 조건 체크
            CreateSystemIfMissing("GameEndingManager");

            // 20. AccessibilityManager — 접근성 설정 초기화 (정적 클래스, 인스턴스 불필요)
            InitializeAccessibilityManager();
        }

        /// <summary>
        /// RevengeListIntegration.Initialize()를 리플렉션으로 호출 (Core→Systems 크로스 어셈블리)
        /// </summary>
        private static void InitializeRevengeListIntegration()
        {
            var type = FindTypeInAssemblies("RevengeListIntegration");
            if (type == null)
            {
                Debug.LogWarning("[GameManager] RevengeListIntegration 타입을 찾을 수 없습니다.");
                return;
            }

            var method = type.GetMethod("Initialize",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (method == null)
            {
                Debug.LogWarning("[GameManager] RevengeListIntegration.Initialize() 메서드를 찾을 수 없습니다.");
                return;
            }

            method.Invoke(null, null);
            Debug.Log("[GameManager] RevengeListIntegration 초기화 완료 (reflection)");
        }

        /// <summary>
        /// AccessibilityManager.Initialize()를 리플렉션으로 호출 (Core→Systems 크로스 어셈블리)
        /// </summary>
        private static void InitializeAccessibilityManager()
        {
            var type = FindTypeInAssemblies("AccessibilityManager");
            if (type == null)
            {
                Debug.LogWarning("[GameManager] AccessibilityManager 타입을 찾을 수 없습니다.");
                return;
            }

            var method = type.GetMethod("Initialize",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (method == null)
            {
                Debug.LogWarning("[GameManager] AccessibilityManager.Initialize() 메서드를 찾을 수 없습니다.");
                return;
            }

            method.Invoke(null, null);
            Debug.Log("[GameManager] AccessibilityManager 초기화 완료 (reflection)");
        }

        // ================================================================
        // EventSystem
        // ================================================================

        private void CreateEventSystemIfMissing()
        {
            System.Type esType = System.Type.GetType("UnityEngine.EventSystems.EventSystem, UnityEngine.UI");
            if (esType == null)
            {
                Debug.LogWarning("[GameManager] EventSystem type not found. Is UnityEngine.UI module present?");
                return;
            }

            System.Type oldModuleType = System.Type.GetType("UnityEngine.EventSystems.StandaloneInputModule, UnityEngine.UI");
            System.Type newModuleType = System.Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");

            var existing = FindAnyObjectByType(esType);
            if (existing != null)
            {
                var existingComponent = existing as Component;
                if (existingComponent != null)
                {
                    // Replace StandaloneInputModule with InputSystemUIInputModule if present
                    if (oldModuleType != null && newModuleType != null)
                    {
                        var oldModule = existingComponent.GetComponent(oldModuleType);
                        if (oldModule != null)
                        {
                            Object.Destroy(oldModule);
                            existingComponent.gameObject.AddComponent(newModuleType);
                            Debug.Log("[GameManager] StandaloneInputModule → InputSystemUIInputModule 교체");
                        }
                    }
                }
                return;
            }

            var go = new GameObject("EventSystem");
            go.AddComponent(esType);

            if (newModuleType != null)
                go.AddComponent(newModuleType);

            Debug.Log("[GameManager] EventSystem + InputSystemUIInputModule 자동 생성됨");
        }

        // ================================================================
        // TimeManager + DayNightCycle + Moon Light
        // ================================================================

        private void CreateTimeAndDayNightCycleIfMissing()
        {
            var tmType = FindTypeInAssemblies("TimeManager");
            if (tmType == null) return;

            var existingTM = FindAnyObjectByType(tmType);
            GameObject go;

            if (existingTM == null)
            {
                go = new GameObject("TimeAndDayNight");
                go.AddComponent(tmType);
                Debug.Log("[GameManager] TimeManager 자동 생성됨");
            }
            else
            {
                go = ((MonoBehaviour)existingTM).gameObject;
            }

            // Create Moon Light BEFORE adding DayNightCycle (so it's ready when DayNightCycle.Start() runs)
            var moonLight = CreateMoonLightIfMissing();

            // DayNightCycle on the same GameObject
            var dncType = FindTypeInAssemblies("DayNightCycle");
            if (dncType != null)
            {
                var existingDNC = go.GetComponent(dncType);
                if (existingDNC == null)
                {
                    var dnc = go.AddComponent(dncType);

                    // Assign moon light via reflection
                    if (moonLight != null)
                    {
                        var moonField = dncType.GetField("_moonLight",
                            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        moonField?.SetValue(dnc, moonLight);
                    }

                    Debug.Log("[GameManager] DayNightCycle 자동 생성됨");
                }
            }
        }

        private Light CreateMoonLightIfMissing()
        {
            var existingMoon = GameObject.Find("MoonLight");
            if (existingMoon != null)
                return existingMoon.GetComponent<Light>();

            var moonGO = new GameObject("MoonLight");
            var moonLight = moonGO.AddComponent<Light>();
            moonLight.type = LightType.Directional;
            moonLight.color = new Color(0.6f, 0.7f, 1.0f); // cool blue-white
            moonLight.intensity = 0.2f;
            moonLight.shadowStrength = 0.3f;

            Debug.Log("[GameManager] Moon Light 자동 생성됨");
            return moonLight;
        }

        // ================================================================
        // Generic system creation
        // ================================================================

        /// <summary>
        /// Searches for a type by short name across Core, Systems, and UI namespaces.
        /// Creates a new GameObject with the component if not already present in the scene.
        /// </summary>
        private void CreateSystemIfMissing(string shortName)
        {
            var type = FindTypeAnyNamespace(shortName);
            if (type == null)
            {
                Debug.LogWarning($"[GameManager] {shortName} type not found in any namespace.");
                return;
            }

            var existing = FindAnyObjectByType(type);
            if (existing != null) return;

            var go = new GameObject(shortName);
            go.AddComponent(type);
            Debug.Log($"[GameManager] {shortName} 자동 생성됨");
        }

        // ================================================================
        // LoadingScreen (LoadingManager + LoadingScreenUI on same GO)
        // ================================================================

        private void CreateLoadingScreenSystemIfMissing()
        {
            var lmType = FindTypeInAssemblies("LoadingManager");
            var lsType = FindTypeInAssemblies("LoadingScreenUI");

            if (lmType == null || lsType == null) return;

            var existingLM = FindAnyObjectByType(lmType);
            if (existingLM != null) return;

            var go = new GameObject("LoadingScreen");
            go.AddComponent(lmType);
            go.AddComponent(lsType);
            Debug.Log("[GameManager] LoadingScreen (LoadingManager + LoadingScreenUI) 자동 생성됨");
        }

        /// <summary>
        /// Searches for a type by short name across Core, Systems, and UI namespaces
        /// in all loaded assemblies.
        /// </summary>
        private static System.Type FindTypeAnyNamespace(string typeName)
        {
            // Extended namespace list to include common Unity/project namespaces
            foreach (var ns in new[]
            {
                "",
                "ProjectName.Systems.",
                "ProjectName.Core.",
                "ProjectName.UI.",
                "ProjectName.",           // Fallback for root namespace
                "UI.",                    // Common UI namespace
                "Systems.",               // Common Systems namespace
                "Core.",                  // Common Core namespace
            })
            {
                foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    var type = asm.GetType(ns + typeName);
                    if (type != null) return type;
                }
            }
            return null;
        }

        // [TEST27-68차] 파괴자 추적 — 플레이 중 공유 GO가 파괴되면 그 위의 시스템(GSM/ArmorVisual 등)의
        // 구독·Update가 함께 죽는다(66~67차 실측). OnDestroy 스택트레이스로 파괴 경로를 확정한다.
        private void OnDestroy()
        {
            Debug.Log($"[GameManager] OnDestroy 호출됨 — 파괴 스택트레이스:\n{System.Environment.StackTrace}");
        }
    }
}