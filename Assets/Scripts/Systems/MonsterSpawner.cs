using UnityEngine;
using System.Collections.Generic;
using ProjectName.Core;
using ProjectName.Core.Data;
using ProjectName.Systems.Animation;
using ProjectName.Systems.Animation.Procedural;
#pragma warning disable 0414

namespace ProjectName.Systems
{
    /// <summary>
    /// MonsterSpawner — 영지 난이도(RingDifficultyData) 기반으로 몬스터 22종을 자동 배치.
    /// 
    /// 배치 규칙 (맵 반경 1000m, 왕실 중심(0,0,0)=강, 멀수록 약):
    ///   Ring 4 (중앙 0~250m, 매우 어려움) : Intermediate + Advanced        총 2마리 (밤 4)
    ///   Ring 3 (250~500m, 어려움)         : Intermediate + Advanced        총 6마리 (밤 12)
    ///   Ring 2 (500~800m, 보통)           : Beginner + Intermediate       총 12마리 (밤 24)
    ///   Ring 1 (800~1000m, 쉬움)          : Beginner + Intermediate(약세)  총 11마리 (밤 22)
    ///   황제국 (최종)                     : Intermediate + Advanced        2~4마리
    ///   
    /// 링당 총 마리수 = 면적 × 밀도상수(10마리/km²) — 종별 누적 없음.
    /// 링 총 마리수를 티어 가중치(시간대 확률)로 분배 후, 티어 내 종에 균등 분배.
    /// 밤: 총 마리수 ×2.0. 중앙으로 갈수록 레벨 보너스 증가(연속).
    /// Fixed seed로 재현 가능.
    /// 
    /// C18-02: 시간대별 스폰 (Day/Evening/Night)
    /// C18-03: 밤 리스폰 속도 증가
    /// C18-04: 밤눈 이펙트 (emissive glow)
    /// Animation: ModelAnimatorAssigner로 4족/비인간형/비행/수영 분기 자동 처리
    /// </summary>
    public class MonsterSpawner : MonoBehaviour
    {
        [System.Serializable]
        public class SpawnConfig
        {
            [Header("Spawn Ring Zones (meters from center — 맵 반경 1000m)")]
            public float safeRadius = 250f;          // Ring4 중심부 경계
            public float advancedInner = 0f;         // 🔴 중앙 0~250m (강한 종)
            public float advancedOuter = 250f;
            public float intermediateInner = 250f;   // 🟡 250~800m
            public float intermediateOuter = 800f;
            public float beginnerInner = 800f;       // 🟢 800~1000m (가장 약함)
            public float beginnerOuter = 1000f;      // 맵 반경 1000m
        }

        // ===== C18-02: 시간대 열거형 =====
        public enum TimePeriod
        {
            Day,      // 6:00 ~ 18:00
            Evening,  // 18:00 ~ 20:00, 4:00 ~ 6:00
            Night     // 20:00 ~ 4:00
        }

        // ===== C18-02: 스폰 확률표 =====
        [System.Serializable]
        public class SpawnProbabilities
        {
            public float common = 0.8f;   // basic monsters
            public float elite = 0.15f;   // strong monsters
            public float boss = 0.05f;    // boss-grade

            public SpawnProbabilities() { }
            public SpawnProbabilities(float common, float elite, float boss)
            {
                this.common = common; this.elite = elite; this.boss = boss;
            }
        }

        // ===== C18-03: 총기반 밤 리스폰 =====
        [System.Serializable]
        public class RespawnThreshold
        {
            public float checkInterval = 10f;
            public int minMonstersPerTier = 3;
        }

        // ===== Serialized Fields =====
        [Header("Spawn Configuration")]
        [SerializeField] private SpawnConfig _config = new SpawnConfig();
        [SerializeField] private int _randomSeed = 42;

        [Header("Center Level Boost (중앙 레벨 강화)")]
        [SerializeField] private float _centerLevelBonusMax = 5f; // 원점(0m) 최대 레벨 보너스
        [SerializeField] private float _mapRadius = 1000f;        // 보너스가 0이 되는 거리(맵 반경)

        [Header("Visual Prefab")]
        [SerializeField] private GameObject _monsterPrefab; // null이면 GLB 로드

        [Header("Spawned Monsters")]
        [SerializeField] private List<GameObject> _spawnedMonsters = new List<GameObject>();
        private Transform _playerT; // 플레이어 주변 스폰용 캐시

        // ===== C18-02: 시간대별 확률 =====
        [Header("Time-Aware Spawning (C18)")]
        // P-3: 모든 시간대 초보(common) 위주 유지 + 밤에도 초보 과반 (강한 종은 소량)
        [SerializeField] private SpawnProbabilities _dayProb = new SpawnProbabilities(0.75f, 0.22f, 0.03f);
        [SerializeField] private SpawnProbabilities _eveningProb = new SpawnProbabilities(0.65f, 0.30f, 0.05f);
        [SerializeField] private SpawnProbabilities _nightProb = new SpawnProbabilities(0.55f, 0.35f, 0.10f);

        // ===== C18-03: 밤 리스폰 =====
        [Header("Night Respawn (C18-03)")]
        [SerializeField] private float _nightRespawnRateMultiplier = 2.0f;
        [SerializeField] private RespawnThreshold _respawnThreshold = new RespawnThreshold();
        private float _lastRespawnCheck;

        // ===== C18-04: 밤눈 이펙트 =====
        [Header("Night Eye Effect (C18-04)")]
        [SerializeField] private bool _addNightEyeEffect = true;
        [SerializeField] private Color _nightEyeColor = new Color(1f, 0.8f, 0.2f);
        [SerializeField] private float _nightEyeIntensity = 1.5f;
        private float _lastEyeUpdate;

        // ===== 스폰 일시중지 스위치 (2026-09-03) =====
        // 사용자 지시: "지형을 고칠 때까지 몬스터 스폰 잠시 중단" — 렉 원인 차단을 위해 완전 차단.
        // 지형 고도화 완료 후 false로 변경 (또는 SetPaused(false) 호출). 메인씬 복귀를 위해 false로 되돌림.
        public static bool SpawningPaused = false;

        /// <summary>런타임에서 스폰 일시중지/재개를 토글한다. 값이 실제 변경될 때만 로그를 남긴다.</summary>
        public static void SetPaused(bool paused)
        {
            if (SpawningPaused == paused) return;
            SpawningPaused = paused;
            Debug.Log($"[MonsterSpawner] 스폰 일시중지 {(paused ? "설정(중단)" : "해제(재개)")} — SpawningPaused={paused}");
        }

        /// <summary>생성된 몬스터 수</summary>
        public int TotalSpawned => _spawnedMonsters.Count;

        /// <summary>C18-02: 현재 시간대</summary>
        public TimePeriod CurrentPeriod { get; private set; }

        // 캐시된 몬스터 모델 프리팹 (Resources.Load 중복 방지)
        private static Dictionary<string, GameObject> _loadedMonsterModels = new Dictionary<string, GameObject>();

        // ===== 생명주기 =====
        private void Start()
        {
            if (SpawningPaused)
            {
                Debug.Log("[MonsterSpawner] 지형 고도화 전까지 스폰 일시중지 (SpawningPaused=true)");
                return;
            }
            SpawnAll();
        }

        private void OnEnable()
        {
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnTimeChanged += OnTimeChanged;
                TimeManager.Instance.OnDayNightChanged += OnDayNightChanged;
            }
        }

        private void OnDisable()
        {
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnTimeChanged -= OnTimeChanged;
                TimeManager.Instance.OnDayNightChanged -= OnDayNightChanged;
            }
        }

        private void Update()
        {
            // 스폰 일시중지 중에는 스폰·리스폰·밤눈 이펙트 등 모든 몬스터 조작 차단.
            if (SpawningPaused) return;

            if (TimeManager.Instance != null)
            {
                TimePeriod actual = GetTimePeriod(TimeManager.Instance.Hour);
                if (actual != CurrentPeriod)
                {
                    CurrentPeriod = actual;
                    RefreshSpawn();
                    return;
                }
            }

            if (Time.time - _lastRespawnCheck >= _respawnThreshold.checkInterval)
            {
                _lastRespawnCheck = Time.time;
                CheckAndRespawn();
            }

            if (_addNightEyeEffect && Time.time - _lastEyeUpdate >= 30f)
            {
                _lastEyeUpdate = Time.time;
                UpdateNightEyeEffect();
            }
        }

        // ===== C18-02: 시간대 계산 =====
        public TimePeriod GetTimePeriod(int hour)
        {
            if (hour >= 6 && hour < 18) return TimePeriod.Day;
            if ((hour >= 18 && hour < 20) || (hour >= 4 && hour < 6)) return TimePeriod.Evening;
            return TimePeriod.Night;
        }

        private void OnDayNightChanged(bool isDay)
        {
            if (SpawningPaused) return;
            RefreshSpawn();
        }

        private void OnTimeChanged(int hour, int minute)
        {
            if (SpawningPaused) return;

            TimePeriod newPeriod = GetTimePeriod(hour);
            if (newPeriod != CurrentPeriod)
            {
                CurrentPeriod = newPeriod;
                RefreshSpawn();
            }
        }

        /// <summary>
        /// 현재 영지 난이도에 맞게 몬스터 재배치
        /// </summary>
        public void RefreshSpawn()
        {
            if (SpawningPaused) return;
            ClearAll();
            SpawnAll();
        }

        // ===== 영지 난이도 기반 스폰 (핵심 수정) =====
        public void SpawnAll()
        {
            if (SpawningPaused) return;
            ClearAll();
            Random.InitState(_randomSeed);

            TimeManager tm = TimeManager.Instance;
            int currentHour = tm != null ? tm.Hour : 12;
            CurrentPeriod = GetTimePeriod(currentHour);
            SpawnProbabilities prob = GetCurrentProbabilities();

            // 현재 영지 난이도 조회
            TerritoryDifficulty difficulty = GetCurrentTerritoryDifficulty();
            MonsterTier[] tiers = RingDifficultyData.GetMonsterTiersForDifficulty(difficulty);
            Vector2Int countRange = RingDifficultyData.GetMonsterCountRange(difficulty);

            // 밤 배수(×2.0): 링당 총 마리수에 적용
            float nightMult = (CurrentPeriod == TimePeriod.Night) ? _nightRespawnRateMultiplier : 1f;
            int totalCount = Mathf.Max(1, Mathf.RoundToInt(Random.Range(countRange.x, countRange.y + 1) * nightMult));

            Debug.Log($"[MonsterSpawner] Territory Difficulty: {difficulty}, Tiers: {string.Join(",", tiers)}, Ring Total: {totalCount}마리 (밤배수 x{nightMult:0.#})");

            // 링당 총 마리수 → 티어 가중치 분배 (종별 누적 없음)
            int[] tierShares = DistributeCountByWeight(totalCount, tiers, prob);
            for (int i = 0; i < tiers.Length; i++)
            {
                SpawnTierByDifficulty(tiers[i], tierShares[i]);
            }

            Debug.Log($"[MonsterSpawner] ✅ 총 {_spawnedMonsters.Count}마리 배치 완료! (초반={CountByTier(MonsterTier.Beginner)}, 중반={CountByTier(MonsterTier.Intermediate)}, 후반={CountByTier(MonsterTier.Advanced)}) [기간={CurrentPeriod}]");

            _lastEyeUpdate = Time.time;
            UpdateNightEyeEffect();
        }

        private SpawnProbabilities GetCurrentProbabilities()
        {
            return CurrentPeriod switch
            {
                TimePeriod.Evening => _eveningProb,
                TimePeriod.Night => _nightProb,
                _ => _dayProb
            };
        }

        /// <summary>
        /// 링 총 마리수를 티어 가중치(시간대 확률) 비율로 정수 분배한다.
        /// 합계가 정확히 total이 되도록 보정하며, total >= 티어 수면 티어당 최소 1마리 보장.
        /// </summary>
        private int[] DistributeCountByWeight(int total, MonsterTier[] tiers, SpawnProbabilities prob)
        {
            int n = tiers.Length;
            int[] shares = new int[n];
            if (n == 0 || total <= 0) return shares;

            float[] weights = new float[n];
            float weightSum = 0f;
            for (int i = 0; i < n; i++)
            {
                weights[i] = Mathf.Max(0.01f, GetSpawnWeight(tiers[i], prob));
                weightSum += weights[i];
            }

            int allocated = 0;
            for (int i = 0; i < n; i++)
            {
                shares[i] = Mathf.RoundToInt(total * weights[i] / weightSum);
                allocated += shares[i];
            }

            // 최소 1마리 보장 (총 마리수가 티어 수 이상일 때)
            if (total >= n)
            {
                for (int i = 0; i < n; i++)
                {
                    if (shares[i] < 1) { shares[i] = 1; allocated++; }
                }
            }

            // 합계 보정 — 정확히 total이 되도록
            while (allocated > total)
            {
                int idx = -1, maxVal = 0;
                for (int i = 0; i < n; i++)
                    if (shares[i] > maxVal) { maxVal = shares[i]; idx = i; }
                if (idx < 0) break;
                if (maxVal <= 1 && total >= n) break; // 티어당 최소 1마리 유지
                shares[idx]--; allocated--;
            }
            while (allocated < total)
            {
                int idx = -1; float bestW = -1f;
                for (int i = 0; i < n; i++)
                    if (weights[i] > bestW) { bestW = weights[i]; idx = i; }
                if (idx < 0) break;
                shares[idx]++; allocated++;
            }

            return shares;
        }

        /// <summary>
        /// 티어 스폰 — 티어 몫(tierShare)을 티어 내 종 수에 균등 분배 (종별 누적 없음).
        /// 종 수가 티어 몫보다 크면 일부 종만 스폰하여 중복 스폰을 최소화한다.
        /// </summary>
        private void SpawnTierByDifficulty(MonsterTier tier, int tierShare)
        {
            if (tierShare <= 0) return;

            var tierPool = MonsterDatabase.GetByTier(tier);
            if (tierPool.Count == 0) return;

            int speciesCount = tierPool.Count;
            int perSpecies = tierShare / speciesCount;
            int remainder = tierShare % speciesCount; // 남은 몫은 앞쪽 종에 1마리씩

            for (int s = 0; s < speciesCount; s++)
            {
                int count = perSpecies + (s < remainder ? 1 : 0);
                if (count <= 0) continue; // 몫 < 종 수 → 일부 종만 스폰

                for (int i = 0; i < count; i++)
                {
                    Vector3 pos = RandomPositionInTerritory(tierPool[s]);
                    GameObject go = CreateMonster(tierPool[s], pos);
                    if (go != null) _spawnedMonsters.Add(go);
                }
            }
        }

        private float GetSpawnWeight(MonsterTier tier, SpawnProbabilities prob)
        {
            return tier switch
            {
                MonsterTier.Beginner => prob.common,
                MonsterTier.Intermediate => prob.elite,
                MonsterTier.Advanced => prob.boss,
                _ => 0.5f
            };
        }

        /// <summary>
        /// 몬스터 스폰 위치: 플레이어 주변 30~220m 링 (10배 마리수 분산 — 어디를 탐험하든 조우 가능).
        /// (기존: TerritoryManager 중심=원점 기반이라 스폰 지점에서 900m 밖에 생성돼 안 보였음)
        /// y는 지형 콜라이더 raycast(와인딩 픽스로 정상 동작)로 표면에 배치.
        /// </summary>
        private Vector3 RandomPositionInTerritory(MonsterDef def)
        {
            // 플레이어 참조 캐시
            if (_playerT == null)
            {
                var p = GameObject.FindGameObjectWithTag("Player");
                if (p != null) _playerT = p.transform;
            }

            TerritoryManager tm = TerritoryManager.Instance;
            Vector3 center = _playerT != null ? _playerT.position
                           : (tm != null ? tm.GetTerritoryCenter() : transform.position);

            TerritoryDifficulty diff = GetCurrentTerritoryDifficulty();
            float radius = GetTerritoryRadius(diff);

            // 플레이어 중심 스폰: 화면 밖 30m ~ 조우 거리 220m 링 (10배 마리수 분산)
            float minR = _playerT != null ? 30f : 0f;
            float maxR = _playerT != null ? Mathf.Clamp(radius * 0.9f, 40f, 220f) : radius * 0.9f;

            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            float offset = Random.Range(minR, maxR);
            float x = Mathf.Cos(angle) * offset;
            float z = Mathf.Sin(angle) * offset;

            float y = 0f;
            var ray = new Ray(new Vector3(center.x + x, 100f, center.z + z), Vector3.down);
            if (Physics.Raycast(ray, out var hit, 200f, LayerMask.GetMask("Ground", "Terrain")))
            {
                y = hit.point.y;
            }

            return new Vector3(center.x + x, y, center.z + z);
        }

        private float GetTerritoryRadius(TerritoryDifficulty diff)
        {
            // 링 대역폭(새 맵 반경 1000m 기준) — 스폰 산포 반경용
            return diff switch
            {
                TerritoryDifficulty.Ring1 => 200f,   // 800~1000m
                TerritoryDifficulty.Ring2 => 300f,   // 500~800m
                TerritoryDifficulty.Ring3 => 250f,   // 250~500m
                TerritoryDifficulty.Ring4 => 250f,   // 0~250m
                TerritoryDifficulty.Empire => 250f,
                _ => 200f
            };
        }

        /// <summary>
        /// 현재 영지 난이도 조회 (TerritoryManager 연동)
        /// </summary>
        private TerritoryDifficulty GetCurrentTerritoryDifficulty()
        {
            TerritoryManager tm = TerritoryManager.Instance;
            if (tm != null)
            {
                var def = tm.CurrentDefinition;
                if (def.id.nation != NationType.None) return def.difficulty;
            }
            // P-4: 스포너 원점이 아닌 플레이어 위치 기준으로 판정
            if (_playerT == null)
            {
                var player = GameObject.FindGameObjectWithTag("Player");
                if (player != null) _playerT = player.transform;
            }
            return DetermineTerritoryDifficulty(_playerT != null ? _playerT.position : transform.position);
        }

        // ===== 기존 메서드들 (호환성 유지) =====
        private TerritoryDifficulty DetermineTerritoryDifficulty(Vector3 pos)
        {
            // P-4: 맵 중심(왕실 원점) 기준 거리로 Ring 판정 (중심에 가까울수록 강한 링)
            // 맵 반경 1000m 기준: Ring4 <250m, Ring3 250~500m, Ring2 500~800m, Ring1 800m+
            float dist = Vector3.Distance(Vector3.zero, pos);
            if (dist < 250f) return TerritoryDifficulty.Ring4;
            if (dist < 500f) return TerritoryDifficulty.Ring3;
            if (dist < 800f) return TerritoryDifficulty.Ring2;
            return TerritoryDifficulty.Ring1;
        }

        private Vector3 RandomPositionInRing(float innerR, float outerR)
        {
            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            float radius = Random.Range(innerR, outerR);
            float x = Mathf.Cos(angle) * radius;
            float z = Mathf.Sin(angle) * radius;
            return new Vector3(x, 0f, z);
        }

        /// <summary>
        /// 몬스터 게임오브젝트 생성 (핵심: ModelAnimatorAssigner 부착으로 애니메이션 분기)
        /// </summary>
        private GameObject CreateMonster(MonsterDef def, Vector3 position)
        {
            if (def == null)
            {
                Debug.LogError("[MonsterSpawner] CreateMonster: def가 null입니다!");
                return null;
            }

            GameObject go;

            if (_monsterPrefab != null)
            {
                go = Instantiate(_monsterPrefab, position, Quaternion.identity, transform);
            }
            else
            {
                string modelPath = GetMonsterModelPath(def.id);
                if (!string.IsNullOrEmpty(modelPath))
                {
                    GameObject modelPrefab;
                    if (!_loadedMonsterModels.TryGetValue(modelPath, out modelPrefab))
                    {
                        modelPrefab = Resources.Load<GameObject>($"Models/UserProvided/{modelPath}");
                        _loadedMonsterModels[modelPath] = modelPrefab;
                    }

                    if (modelPrefab != null)
                    {
                        go = Instantiate(modelPrefab, position, Quaternion.identity, transform);
                    }
                    else
                    {
                        go = CreatePrimitiveMonster(def, position);
                    }
                }
                else
                {
                    go = CreatePrimitiveMonster(def, position);
                }
            }

            go.name = $"Monster_{def.id}_{Random.Range(10000, 99999)}";
            go.tag = "Monster";

            // [핵심] ModelAnimatorAssigner 부착 → GLB 타입 자동 감지 → Biped/Quadruped/Special 분기
            var assigner = go.GetComponent<ProjectName.Systems.Animation.ModelAnimatorAssigner>();
            if (assigner == null) assigner = go.AddComponent<ProjectName.Systems.Animation.ModelAnimatorAssigner>();

            // [6.13 클립 애니 스폰 연결] 정체 전달 — 상단 개명(go.name = "Monster_{id}_NNNNN")으로 이름 매칭이
            // 깨지므로 클립 보유 종은 컨트롤러 정체를 Hint로 전달한다. AddComponent 시점 Awake는 Hint 없이
            // 절차 경로로 붙었으므로 ApplyControllerHint가 절차 컴포넌트를 정리하고 클립 분기부터 재설정한다
            // (Force* 재정렬과 동일 패턴). 클립 미보유 종(표 조회 실패)은 Hint 없이 기존 절차 경로 유지.
            if (ProjectName.Systems.Animation.MonsterClipAnimator.TryGetControllerHint(def.id, out var controllerHint))
                assigner.ApplyControllerHint(controllerHint);

            // AnimalAI 컴포넌트
            AnimalAI ai = go.GetComponent<AnimalAI>();
            if (ai == null) ai = go.AddComponent<AnimalAI>();
            ai.SetMonsterId(def.id);

            // [257차 P-A 후속] 전투원 상태이상 컴포넌트 자동 부착(멱등 Ensure) — GuardPlaceholder.Awake와 동일 패턴
            CombatantStatusEffectSystem.Ensure(go);

            // [핵심] MonsterSkillSystem 부착 (몬스터별 고유 스킬 패턴)
            var skillSys = go.GetComponent<MonsterSkillSystem>();
            if (skillSys == null) skillSys = go.AddComponent<MonsterSkillSystem>();

            // [핵심] SpecialCreatureAnimator for non-biped/non-quadruped (Spider, Clam, Slime 등)
            if (!def.isQuadruped && !IsBiped(def.id))
            {
                var special = go.GetComponent<SpecialCreatureAnimator>();
                if (special == null) special = go.AddComponent<SpecialCreatureAnimator>();
                special.creatureType = GetSpecialCreatureType(def.id);
                // [6.13 확장 — 기타 6종] 절차 이동 모듈 라우팅 — def.id로 신규 CreatureLocomotion
                // 모듈(Crawl/Slither/Blob/Flap/Clam)을 지정한다. 미등록 id는 None(기존 creatureType 동작 유지).
                special.ApplyCreatureModule(def.id);
            }

            // [5.3.5] 몬스터 레벨 적용
            ApplyMonsterLevel(ai);

            // C18-04: 밤눈 이펙트 적용
            if (_addNightEyeEffect && IsNightTime()) ApplyNightEyeEffect(go);

            return go;
        }

        /// <summary>
        /// [5.3.5] 몬스터 레벨 시스템 적용
        /// MonsterLevelManager를 통해 영지 난이도 기반 레벨 생성 및 적용
        /// MonsterLevelLabel 컴포넌트 추가
        /// </summary>
        private void ApplyMonsterLevel(AnimalAI ai)
        {
            if (ai == null) return;

            MonsterLevelManager lvlMgr = MonsterLevelManager.Instance;
            if (lvlMgr == null)
            {
                Debug.LogWarning("[MonsterSpawner] MonsterLevelManager 인스턴스가 없습니다. 기본 레벨 1 사용.");
                return;
            }

            // 영지 난이도 결정 (맵 중심 원점 기준 — P-4)
            TerritoryDifficulty difficulty = DetermineTerritoryDifficulty(ai.transform.position);

            // 레벨 생성 및 적용
            int level = lvlMgr.GetMonsterLevel(difficulty, ai.Tier);

            // 중앙 레벨 강화: 원점(왕실 중심 0,0,0)에서 가까울수록 레벨 보너스 증가 (링 안에서도 연속)
            // distBonus = round(MaxBonus × (1 - dist/mapRadius)) — 중심(0m)=+Max, 맵 가장자리(1000m)=+0
            // 기존 Ring 보너스(GetMonsterLevel 내 적용)와 합산, 최대 MaxLevel로 클램프.
            float distFromCenter = Vector3.Distance(Vector3.zero, ai.transform.position);
            float centerT = Mathf.Clamp01(1f - distFromCenter / Mathf.Max(1f, _mapRadius));
            int distBonus = Mathf.RoundToInt(_centerLevelBonusMax * centerT);
            int maxLevel = (lvlMgr.Data != null) ? lvlMgr.Data.MaxLevel : 50;
            level = Mathf.Clamp(level + distBonus, 1, maxLevel);
            ai.SetLevel(level);

            // MonsterLevelLabel 추가 — LabelFactory 통해 생성 (Systems→UI 의존성 제거)
            // [UtkActive 게이트] UTK 이름표 활성 시 레거시 IMGUI 레벨 라벨 부착 차단 — UTK 몬스터 이름표가
            // 티어색 레벨 배지로 레벨을 이미 표기하므로 동시 표기 시 레벨이 두 번 렌더된다(이중 렌더 제거).
            // 근거: UIToolkitBootstrap 은퇴 목록(GuardHeadUI/MonsterHeadUI/NameplateDisplay)에 본 라벨이
            // 없어 자가 은퇴 대신 부착 단계 게이트로 차단(선례: HotbarUI UtkActive 게이트). UTK 미부트
            // (PanelSettings 부재 등) 시엔 게이트가 열려 레거시 라벨이 폴백으로 유지된다.
            if (LabelFactory.CreateLabel != null && !ProjectName.Core.UITransitionState.UtkActive)
            {
                LabelFactory.CreateLabel(ai.gameObject, level);
            }
            else
            {
                // 이미 붙어있으면 ILevelLabel로 접근
                ILevelLabel label = ai.GetComponent<ILevelLabel>();
                if (label != null)
                    label.SetLevel(level);
            }

            Debug.Log($"[MonsterSpawner] {ai.MonsterId} Lv.{level} ({difficulty}, dist {distFromCenter:0}m, 중심보너스 +{distBonus})");
        }

        /// <summary>
        /// 몬스터 ID가 2족(biped)인지 확인 (isQuadruped=false이면서 SpecialCreature가 아닌 경우)
        /// </summary>
        private bool IsBiped(string monsterId)
        {
            // [2026-09-14(50차 후속)] 2족(사람형) 5종 wild_troll/ogre/minotaur/banshee/shadow_assassin 을
            // quadrupedIds 에서 제거. 기존에는 4족 목록에 포함되어 IsBiped가 false를 반환하고,
            // 스폰 시 SpecialCreatureAnimator 부착 게이트(!def.isQuadruped && !IsBiped)를 통과해
            // GetSpecialCreatureType 폴백(Spider)이 오부착되어 2족 절차 애니(ProceduralAnimationController)와
            // 병존/충돌하는 문제가 있었다. 제거 후 이 5종은 아래 def != null && !def.isQuadruped 경로로
            // IsBiped=true가 되어 SpecialCreatureAnimator가 부착되지 않고 2족 절차 애니가 단독 동작한다.
            // (fire_lizard/salamander/swamp_croc 등 실제 4족은 유지, stone_golem은 원래 목록에 없음)
            string[] quadrupedIds = { "wolf", "boar", "deer", "fox", "bear", "slime", "golem", "fire_lizard",
                "salamander", "swamp_croc", "snake", "hedgehog", "griffin", "manticore" };

            // [2026-09-14(49차 후속)] forest_spirit/bat/crow/poison_snake 를 특수형 목록에 추가.
            // 기존 누락으로 isQuadruped=false인 숲정령(forest_spirit)이 IsBiped=true로 잘못 분류되어
            // SpecialCreatureAnimator(Spirit) 부착 게이트를 통과하지 못하고 쿼드/2족 경로로 흘렀다.
            string[] specialIds = { "spider", "clam", "spirit", "forest_spirit", "deep_clam", "ice_spider", "bat", "crow", "poison_snake" };

            if (System.Array.Exists(quadrupedIds, id => id == monsterId)) return false;
            if (System.Array.Exists(specialIds, id => id == monsterId)) return false;

            var def = MonsterDatabase.Get(monsterId);
            if (def != null && !def.isQuadruped && !System.Array.Exists(specialIds, id => id == monsterId)) return true;

            return false;
        }

        private SpecialCreatureAnimator.CreatureType GetSpecialCreatureType(string monsterId)
        {
            return monsterId switch
            {
                "spider" or "ice_spider" => SpecialCreatureAnimator.CreatureType.Spider,
                // [2026-09-14(49차 후속)] bat/crow/poison_snake 폴백 명시 —
                // 날개 본 매핑 시 펄럭 폴백(bat/crow), 본 전무 시 부유 폴백(poison_snake)
                "bat" or "crow" or "poison_snake" => SpecialCreatureAnimator.CreatureType.Spider,
                "clam" or "deep_clam" => SpecialCreatureAnimator.CreatureType.Clam,
                "slime" => SpecialCreatureAnimator.CreatureType.Slime,
                "forest_spirit" => SpecialCreatureAnimator.CreatureType.Spirit,
                "giant_clam" or "deep_clam" => SpecialCreatureAnimator.CreatureType.LargeMonster,
                _ => SpecialCreatureAnimator.CreatureType.Spider
            };
        }

        private string GetMonsterModelPath(string monsterId)
        {
            // [6.13 클립 애니 스폰 연결] 클립 보유 13종 def.id → VARCO 원본 GLB(Resources/Models/UserProvided
            // 등록, VARCO_ 프리픽스) 우선 조회 — 단일 소스는 MonsterClipAnimator.DefIdToSpawnModelPath.
            // 구형 *_Rigged 스폰 GLB는 VARCO 원본과 골격 경로가 불일치(노드명 교집합 0% 실측,
            // MonsterClipAnimator 상단 주석)하여 클립 바인딩이 성립하지 않으므로 클립 종은 VARCO 원본 필수.
            // 클립 미보유 종(rabbit/griffin/manticore/swamp_croc 등)은 아래 기존 스위치 그대로 — 절차 애니 보호.
            if (!string.IsNullOrEmpty(monsterId)
                && ProjectName.Systems.Animation.MonsterClipAnimator.DefIdToSpawnModelPath.TryGetValue(monsterId, out var varcoPath))
                return varcoPath;

            // [6.13 확장 — 기타 6종] 절차 애니 유지 종(spider/poison_snake/slime/clam/bat/crow 계열)도
            // VARCO 원본 GLB로 스폰한다 — 별도 표(ProceduralDefIdToSpawnModelPath) 조회.
            // 이 종들은 {이름}_AC 컨트롤러가 없어 TryGetControllerHint가 false → 아래 Hint 전달 경로가
            // 발동하지 않고 절차 애니 경로(SpecialCreatureAnimator/Quadruped 절차 시스템)가 그대로 보호된다.
            if (!string.IsNullOrEmpty(monsterId)
                && ProjectName.Systems.Animation.MonsterClipAnimator.TryGetProceduralSpawnModelPath(monsterId, out var varcoProcPath))
                return varcoProcPath;

            return monsterId switch
            {
                "rabbit" => "Rabbit_Rigged",
                "poison_snake" => "Snake_Rigged",
                "bat" => "Bat_Rigged",
                "giant_rat" => "Big_Mouse_Rigged",
                "crow" => "Crow_Rigged",
                "slime" => "Slime_Rigged",
                "swamp_croc" => "Swamp_Alligator_Rigged",
                "griffin" => "Griffon_Rigged",
                "manticore" => "Manticore_Rigged",
                _ => ""
            };
        }

        /// <summary>
        /// 프리팹이 없을 때 Primitive 도형으로 몬스터 생성
        /// </summary>
        private GameObject CreatePrimitiveMonster(MonsterDef def, Vector3 position)
        {
            PrimitiveType primitive = def.tier switch
            {
                MonsterTier.Beginner => PrimitiveType.Sphere,
                MonsterTier.Intermediate => PrimitiveType.Capsule,
                MonsterTier.Advanced => PrimitiveType.Cube,
                _ => PrimitiveType.Sphere
            };

            GameObject go = GameObject.CreatePrimitive(primitive);
            go.transform.position = position;
            go.transform.SetParent(transform);

            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                    ?? Shader.Find("Standard")
                    ?? Shader.Find("Diffuse");
                r.material = new Material(shader);
                r.material.color = def.gizmoColor;

                if (_addNightEyeEffect && IsNightTime())
                {
                    r.material.EnableKeyword("_EMISSION");
                    r.material.SetColor("_EmissionColor", _nightEyeColor * _nightEyeIntensity);
                }
            }

            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.useGravity = true;
            rb.isKinematic = true;

            return go;
        }

        private bool IsNightTime()
        {
            if (TimeManager.Instance != null) return TimeManager.Instance.IsNight;
            return CurrentPeriod == TimePeriod.Night;
        }

        private void ApplyNightEyeEffect(GameObject monster)
        {
            if (monster == null) return;

            Transform[] children = monster.GetComponentsInChildren<Transform>(true);
            foreach (Transform child in children)
            {
                if (child.name.Contains("Eye") || child.name.Contains("eye"))
                {
                    Renderer eyeRenderer = child.GetComponent<Renderer>();
                    if (eyeRenderer != null && eyeRenderer.material != null)
                    {
                        eyeRenderer.material.EnableKeyword("_EMISSION");
                        eyeRenderer.material.SetColor("_EmissionColor", _nightEyeColor * _nightEyeIntensity);
                    }
                }
            }
        }

        private void UpdateNightEyeEffect()
        {
            if (!_addNightEyeEffect) return;
            bool isNight = IsNightTime();

            foreach (var go in _spawnedMonsters)
            {
                if (go == null) continue;

                Renderer r = go.GetComponent<Renderer>();
                if (r != null && r.material != null)
                {
                    if (isNight)
                    {
                        r.material.EnableKeyword("_EMISSION");
                        r.material.SetColor("_EmissionColor", _nightEyeColor * _nightEyeIntensity);
                    }
                    else
                    {
                        r.material.DisableKeyword("_EMISSION");
                        r.material.SetColor("_EmissionColor", Color.black);
                    }
                }

                Transform[] children = go.GetComponentsInChildren<Transform>(true);
                foreach (Transform child in children)
                {
                    if (child.name.Contains("Eye") || child.name.Contains("eye"))
                    {
                        Renderer eyeRenderer = child.GetComponent<Renderer>();
                        if (eyeRenderer != null && eyeRenderer.material != null)
                        {
                            if (isNight)
                            {
                                eyeRenderer.material.EnableKeyword("_EMISSION");
                                eyeRenderer.material.SetColor("_EmissionColor", _nightEyeColor * _nightEyeIntensity);
                            }
                            else
                            {
                                eyeRenderer.material.DisableKeyword("_EMISSION");
                                eyeRenderer.material.SetColor("_EmissionColor", Color.black);
                            }
                        }
                    }
                }
            }
        }

        public void ClearAll()
        {
            foreach (var go in _spawnedMonsters)
            {
                if (go != null) Destroy(go);
            }
            _spawnedMonsters.Clear();
        }

        /// <summary>
        /// 링당 총 마리수 기준 리스폰 — 부족분을 티어 가중치로 분배해 보충 (종 랜덤 선택).
        /// 밤에는 목표 마리수도 ×_nightRespawnRateMultiplier(2.0).
        /// </summary>
        private void CheckAndRespawn()
        {
            if (TimeManager.Instance == null) return;

            _spawnedMonsters.RemoveAll(go => go == null);

            TerritoryDifficulty difficulty = GetCurrentTerritoryDifficulty();
            Vector2Int countRange = RingDifficultyData.GetMonsterCountRange(difficulty);
            float nightMult = IsNightTime() ? _nightRespawnRateMultiplier : 1f;
            int targetTotal = Mathf.RoundToInt(countRange.y * nightMult);
            targetTotal = Mathf.Max(targetTotal, _respawnThreshold.minMonstersPerTier);

            int deficit = targetTotal - _spawnedMonsters.Count;
            if (deficit <= 0) return;

            SpawnProbabilities prob = GetCurrentProbabilities();
            MonsterTier[] tiers = RingDifficultyData.GetMonsterTiersForDifficulty(difficulty);
            int[] shares = DistributeCountByWeight(deficit, tiers, prob);

            for (int i = 0; i < tiers.Length; i++)
            {
                var tierPool = MonsterDatabase.GetByTier(tiers[i]);
                if (tierPool.Count == 0) continue;

                for (int j = 0; j < shares[i]; j++)
                {
                    var def = tierPool[Random.Range(0, tierPool.Count)];
                    Vector3 pos = RandomPositionInTerritory(def);
                    GameObject go = CreateMonster(def, pos);
                    if (go != null) _spawnedMonsters.Add(go);
                }
            }
        }

        private int CountByTier(MonsterTier tier)
        {
            int count = 0;
            foreach (var go in _spawnedMonsters)
            {
                if (go == null) continue;
                var ai = go.GetComponent<AnimalAI>();
                if (ai != null && ai.Tier == tier) count++;
            }
            return count;
        }

        public SpawnProbabilities DayProb => _dayProb;
        public SpawnProbabilities EveningProb => _eveningProb;
        public SpawnProbabilities NightProb => _nightProb;
        public float NightRespawnRateMultiplier => _nightRespawnRateMultiplier;

        private void OnDrawGizmosSelected()
        {
            if (_config == null) return;

            Gizmos.color = new Color(0f, 0.5f, 1f, 0.05f);
            Gizmos.DrawWireSphere(transform.position, _config.safeRadius);

            Gizmos.color = new Color(0f, 1f, 0f, 0.15f);
            DrawRing(transform.position, _config.beginnerInner, _config.beginnerOuter);

            Gizmos.color = new Color(1f, 1f, 0f, 0.15f);
            DrawRing(transform.position, _config.intermediateInner, _config.intermediateOuter);

            Gizmos.color = new Color(1f, 0f, 0f, 0.15f);
            DrawRing(transform.position, _config.advancedInner, _config.advancedOuter);
        }

        private void DrawRing(Vector3 center, float innerR, float outerR)
        {
            DrawCircle(center, innerR);
            DrawCircle(center, outerR);
        }

        private void DrawCircle(Vector3 center, float radius)
        {
            int segments = 36;
            float angleStep = 360f / segments;
            Vector3 prev = center + new Vector3(radius, 0, 0);
            for (int i = 1; i <= segments; i++)
            {
                float angle = i * angleStep * Mathf.Deg2Rad;
                Vector3 next = center + new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
        }

        /// <summary>
        /// 에디터에서 배치 다시 하기 (public)
        /// </summary>
        public void RespawnAll()
        {
            if (SpawningPaused) return;
            ClearAll();
            SpawnAll();
        }
    }
}