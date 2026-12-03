using System.Collections.Generic;
using UnityEngine;
using ProjectName.Core;        // [247차] PlayerInventory — WarehouseSystem.GetItems 반환형(CS0246/CS0029 수리)
using ProjectName.Core.Data;   // [247차] TerritoryId/NationType — Setup/GuardTaskSystem 헤더 동일(CS0246/CS0103 수리)

namespace ProjectName.Systems
{
    /// <summary>
    /// [247차] RT프로브 — 배치 병사 생산 검증 실측 수집기(Test_24 전용).
    ///
    /// 수집 원칙 — 위조 금지: GuardTaskSystem의 수확 집계/적립 지점에서 실제로 흘러나오는
    /// 로그(Application.logMessageReceived 실시간 수집)와 WarehouseSystem 저장고 스냅샷
    /// (GetItems 방어적 복사)만 기록한다. 어떤 수치도 재계산/보정하지 않는다.
    ///
    ///  ①병사별 역할 — GuardManager.GetGuardsInTerritory + GuardTaskSystem.GetTask(공개 API)
    ///  ②수확/적립 실측 — [GuardTaskSystem] 로그 라인(원정 채집/채굴/전리품/저장고 적립) 캡처
    ///  ③저장고 전/후 스냅샷 — 사이클 개시(IsCycleRunning false→true)와 종료(true→false) 시점 측정
    ///  ④델타/누적 합계 — 스냅샷 차감(실측)
    ///
    /// 출력: TestOutput/probe247.log (사이클 종료 시마다 append — RenderAuditProbe TestOutput 선례)
    /// </summary>
    public sealed class TestTerritoryProduction247Probe : MonoBehaviour
    {
        public const string ProbeRelPath = "TestOutput/probe247.log";
        private const string TerritoryKey = "East_01";
        private const string LogTag = "[247차][Probe]";

        private static TestTerritoryProduction247Probe _instance;
        private readonly List<string> _captured = new List<string>();
        private readonly Dictionary<string, int> _cumulative = new Dictionary<string, int>();
        private readonly Dictionary<string, string> _displayNames = new Dictionary<string, string>();
        private Dictionary<string, int> _before;
        private bool _cycleRunning;
        private int _cycleIndex;
        private bool _subscribed;

        /// <summary>멱등 부트 — Setup이 호출(중복 GO 방지).</summary>
        public static TestTerritoryProduction247Probe Ensure(GameObject parent = null)
        {
            if (_instance != null) return _instance;
            var existing = FindAnyObjectByType<TestTerritoryProduction247Probe>(FindObjectsInactive.Include);
            if (existing != null) { _instance = existing; return existing; }
            var go = new GameObject("TestTerritoryProduction247Probe");
            if (parent != null) go.transform.SetParent(parent.transform, false);
            _instance = go.AddComponent<TestTerritoryProduction247Probe>();
            return _instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
        }

        private void OnEnable()
        {
            if (_subscribed) return;
            // [247차] 수확 집계/적립 지점 실측 — GuardTaskSystem 로그를 실시간 캡처(소스 무수정 수집 경로)
            Application.logMessageReceived += HandleLog;
            _subscribed = true;
        }

        private void OnDisable()
        {
            if (_subscribed)
                Application.logMessageReceived -= HandleLog;
            _subscribed = false;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        /// <summary>수확 집계/적립 지점 수집 — [GuardTaskSystem] 태그 라인만 버퍼(위조 없음 — 그대로 기록).</summary>
        private void HandleLog(string condition, string stackTrace, UnityEngine.LogType type)   // [247차] LogType은 CombatLog.LogType(ProjectName.Systems)으로 은폐됨 → UnityEngine.LogType 정규화해 LogCallback과 일치(CS0123 수리)
        {
            if (string.IsNullOrEmpty(condition)) return;
            if (condition.IndexOf("[GuardTaskSystem]", System.StringComparison.Ordinal) < 0) return;
            _captured.Add(condition);
        }

        private void Update()
        {
            var gts = GuardTaskSystem.Instance;
            bool running = gts != null && gts.IsCycleRunning;

            if (running && !_cycleRunning)
            {
                // 사이클 개시 — 적립 전 스냅샷(저장고 현재 상태 실측)
                _cycleIndex++;
                _before = Snapshot();
                _captured.Clear();
                Debug.Log($"{LogTag} 사이클 #{_cycleIndex} 개시 — 저장고 스냅샷(적립 전) 확보");
            }
            else if (!running && _cycleRunning)
            {
                // 사이클 종료 — 적립 후 스냅샷 + 섹션 기록
                var after = Snapshot();
                WriteCycleSection(after);
            }
            _cycleRunning = running;
        }

        /// <summary>저장고 스냅샷 — GetItems(방어적 복사)를 품목 id별 수량으로 집계(실측 — 위조 금지).</summary>
        private Dictionary<string, int> Snapshot()
        {
            var map = new Dictionary<string, int>();
            try
            {
                var ws = WarehouseSystem.Instance != null ? WarehouseSystem.Instance : WarehouseSystem.GetOrCreate();
                if (ws == null) return map;
                List<PlayerInventory.ItemSlot> items = ws.GetItems(TerritoryKey);
                foreach (var slot in items)
                {
                    if (slot == null || slot.item == null) continue;
                    if (!map.TryGetValue(slot.item.id, out int cur)) map[slot.item.id] = 0;
                    map[slot.item.id] = map[slot.item.id] + slot.count;
                    if (!_displayNames.TryGetValue(slot.item.id, out _) && !string.IsNullOrEmpty(slot.item.displayName))
                        _displayNames[slot.item.id] = slot.item.displayName;
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"{LogTag} 스냅샷 실패: {e.Message}");
            }
            return map;
        }

        /// <summary>사이클 섹션 기록 — 병사별 역할 / 수확·적립 실측 로그 / 전·후 스냅샷 / 델타 / 누적 합계.</summary>
        private void WriteCycleSection(Dictionary<string, int> after)
        {
            var sb = new System.Text.StringBuilder();
            var tm = TimeManager.Instance;
            int day = tm != null ? tm.CurrentDay : -1;
            sb.AppendLine($"==== [247차] 사이클 #{_cycleIndex} 종료 — Day {day} ({System.DateTime.Now:HH:mm:ss}) ====");

            // ①병사별 역할(공개 API 실측)
            sb.AppendLine("[병사별 역할]");
            try
            {
                var gts = GuardTaskSystem.Instance;
                if (GuardManager.Instance != null && gts != null)
                {
                    var guards = GuardManager.Instance.GetGuardsInTerritory(new TerritoryId(NationType.East, 1));
                    foreach (var g in guards)
                    {
                        if (g == null) continue;
                        sb.AppendLine($"- {g.GuardName}: {gts.GetTask(g)}");
                    }
                }
            }
            catch (System.Exception e) { sb.AppendLine($"- 역할 조회 실패: {e.Message}"); }

            // ②수확 집계/적립 지점 실측 로그(원문 그대로 — 위조 없음)
            sb.AppendLine("[수확/적립 실측 로그(GuardTaskSystem 원문)]");
            if (_captured.Count == 0) sb.AppendLine("(수집된 로그 없음 — 대상 부재 스킵 등)");
            foreach (var line in _captured)
                sb.AppendLine($"  {line}");

            // ③저장고 스냅샷(적립 전/후 — 실측)
            sb.AppendLine($"[저장고 스냅샷 {TerritoryKey} — 적립 전]");
            AppendSnapshot(sb, _before);
            sb.AppendLine($"[저장고 스냅샷 {TerritoryKey} — 적립 후]");
            AppendSnapshot(sb, after);

            // ④델타 + 누적 합계(스냅샷 차감 — 실측)
            sb.AppendLine("[델타(적립 후 − 전)]");
            int deltaKinds = 0, deltaCount = 0;
            var deltaKeys = new List<string>(after.Keys);
            deltaKeys.Sort();
            foreach (var key in deltaKeys)
            {
                int before = _before != null && _before.TryGetValue(key, out int b) ? b : 0;
                int diff = after[key] - before;
                if (diff == 0) continue;
                string name = _displayNames.TryGetValue(key, out var dn) ? dn : key;
                sb.AppendLine($"  + {name}({key}) x{diff:+#;-#;0}");
                if (!_cumulative.TryGetValue(key, out int cum)) _cumulative[key] = 0;
                _cumulative[key] = _cumulative[key] + diff;
                deltaKinds++;
                deltaCount += diff;
            }
            if (deltaKinds == 0) sb.AppendLine("  (변동 없음)");

            sb.AppendLine("[누적 합계(세션 전체 — 실측 합산)]");
            var cumKeys = new List<string>(_cumulative.Keys);
            cumKeys.Sort();
            foreach (var key in cumKeys)
            {
                string name = _displayNames.TryGetValue(key, out var dn) ? dn : key;
                sb.AppendLine($"  {name}({key}) x{_cumulative[key]}");
            }
            if (cumKeys.Count == 0) sb.AppendLine("  (누적 없음)");
            sb.AppendLine();

            try
            {
                string dir = System.IO.Path.GetDirectoryName(ProbeRelPath);
                if (!string.IsNullOrEmpty(dir) && !System.IO.Directory.Exists(dir))
                    System.IO.Directory.CreateDirectory(dir);
                System.IO.File.AppendAllText(ProbeRelPath, sb.ToString());
                Debug.Log($"{LogTag} 📄 사이클 #{_cycleIndex} 기록 — {ProbeRelPath} (적립 {deltaKinds}종 {deltaCount}개)");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"{LogTag} 프로브 기록 실패: {e.Message}");
            }
        }

        private void AppendSnapshot(System.Text.StringBuilder sb, Dictionary<string, int> map)
        {
            if (map == null || map.Count == 0) { sb.AppendLine("  (비어 있음)"); return; }
            var keys = new List<string>(map.Keys);
            keys.Sort();
            foreach (var key in keys)
            {
                string name = _displayNames.TryGetValue(key, out var dn) ? dn : key;
                sb.AppendLine($"  {name}({key}) x{map[key]}");
            }
        }
    }
}
