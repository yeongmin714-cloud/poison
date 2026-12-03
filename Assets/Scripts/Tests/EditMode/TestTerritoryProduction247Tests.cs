using NUnit.Framework;
using UnityEngine;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [247차] 배치 병사 생산 검증 씬(Test_24_TerritoryProduction) 계약 — 소스핀(GuardStatusInteraction245Tests 선례):
    ///  ①부트 핀 — TestTerritoryProductionSetup이 WarehouseSystem.MarkWarehouseBuilt("East_01") 선건설
    ///    + 병사 6명 역할 고정 배정(GuardTaskSystem.AssignTask 호출) 소스핀
    ///  ②역할 매핑 핀 — 사용자 6역할(벌목/채굴/채광/농경/특사/사냥)↔GuardTask enum 매핑 존재
    ///  ③하루 스킵 토글 핀 — TestTerritoryProduction247PanelUTK가 TimeManager GameTime 점프(진짜 진행 경로)
    ///    + 자동 반복(5초 간격) 소스핀
    ///  ④프로브 핀 — Probe가 TestOutput/probe247.log 기록 + 저장고 적립 전/후 스냅샷 수집 소스핀
    ///  ⑤적립 경로 무변경 핀 — GuardTaskSystem의 WarehouseSystem.AddItem 기존 경로 그대로 존재
    /// 실제 부팅/원정/적립은 Play 영역 — EditMode는 소스계약만.
    /// </summary>
    public class TestTerritoryProduction247Tests
    {
        private const string SetupSrc = "Assets/Scripts/Systems/TestTerritoryProductionSetup.cs";
        private const string ProbeSrc = "Assets/Scripts/Systems/TestTerritoryProduction247Probe.cs";
        private const string PanelSrc = "Assets/Scripts/UI/Toolkit/TestTerritoryProduction247PanelUTK.cs";
        private const string GtsSrc = "Assets/Scripts/Systems/GuardTaskSystem.cs";

        // ───────────────────────── ① 부트 핀 ─────────────────────────

        [Test]
        public void Setup_Boot_WarehousePreBuiltAndSixGuardsAssigned()
        {
            var src = System.IO.File.ReadAllText(SetupSrc);
            Assert.That(src, Does.Contain("public const string TestSceneName = \"Test_24_TerritoryProduction\""),
                "씬 게이트 상수 — 씬 파일명(Test_24_TerritoryProduction.unity)과 일치.");
            Assert.That(src, Does.Contain("public const string TerritoryKey = \"East_01\""),
                "소속 영지 키 East_01 상수(저장고/원정 적립 공용).");
            Assert.That(src, Does.Contain("WarehouseSystem.MarkWarehouseBuilt(TerritoryKey);"),
                "①저장고 선건설 — MarkWarehouseBuilt(East_01) [122차 병사 배치 게이트 해소].");
            Assert.That(src, Does.Contain("bool gateOpen = WarehouseSystem.HasWarehouse(TerritoryKey);"),
                "선건설 검증 — HasWarehouse(East_01) 게이트 통과 확인.");
            Assert.That(src, Does.Contain("SpawnSixGuardsAndAssign();"),
                "③병사 6명 스폰 + 역할 고정 배정 진입점(Awake에서 호출).");
            Assert.That(src, Does.Contain("private void SpawnAndAssign(string guardName, Vector3 xzPos, GuardTaskSystem.GuardTask task)"),
                "역할 배정 1인 단위 메서드 — guardName/좌표/GuardTask 서명.");
            Assert.That(src, Does.Contain("GuardTaskSystem.Instance.AssignTask(guard, task);"),
                "역할 배정 호출 — GuardTaskSystem.AssignTask(SoldierManagementUTK 동일 API).");
            Assert.That(src, Does.Contain("GuardManager.Instance.RegisterGuard(new TerritoryId(NationType.East, 1), guard);"),
                "소속 영지 등록 — ResolveGuardTerritory 경로(원정 적립 대상 영지 도출 전제).");
        }

        // ───────────────────────── ② 역할 매핑 핀 ─────────────────────────

        [Test]
        public void Setup_RoleMapping_SixRolesPinnedToGuardTasks()
        {
            var src = System.IO.File.ReadAllText(SetupSrc);
            // 사용자 6역할 이름 상수(로그 대조용 — 실측한 실제 매핑 문자열)
            Assert.That(src, Does.Contain("public const string RoleNameLumber = \"벌목병\";"),
                "역할 1 — 벌목병.");
            Assert.That(src, Does.Contain("public const string RoleNameMinerStone = \"채굴병\";"),
                "역할 2 — 채굴병.");
            Assert.That(src, Does.Contain("public const string RoleNameMinerIron = \"채광병\";"),
                "역할 3 — 채광병.");
            Assert.That(src, Does.Contain("public const string RoleNameFarmer = \"농경병\";"),
                "역할 4 — 농경병.");
            Assert.That(src, Does.Contain("public const string RoleNameEnvoy = \"특사\";"),
                "역할 5 — 특사.");
            Assert.That(src, Does.Contain("public const string RoleNameHunter = \"사냥꾼\";"),
                "역할 6 — 사냥꾼.");
            // 6역할 ↔ GuardTask enum 매핑(소스 실측: 벌목=Mine(Wood)이 ResourceNode 채굴 유일 정합 경로)
            Assert.That(src, Does.Contain("SpawnAndAssign(RoleNameLumber, new Vector3(_woodNodePos.x + 1.5f, 0f, _woodNodePos.z), GuardTaskSystem.GuardTask.Mine);"),
                "벌목 → Mine(Wood 노드 옆 스폰 — FindNearestResourceNode 매칭 결정론화).");
            Assert.That(src, Does.Contain("SpawnAndAssign(RoleNameMinerStone, new Vector3(_stoneNodePos.x - 1.5f, 0f, _stoneNodePos.z), GuardTaskSystem.GuardTask.Mine);"),
                "채굴 → Mine(Stone 노드).");
            Assert.That(src, Does.Contain("SpawnAndAssign(RoleNameMinerIron, new Vector3(_ironNodePos.x + 1.5f, 0f, _ironNodePos.z), GuardTaskSystem.GuardTask.Mine);"),
                "채광 → Mine(IronOre 노드).");
            Assert.That(src, Does.Contain("SpawnAndAssign(RoleNameFarmer, new Vector3(_farmPos.x + 4f, 0f, _farmPos.z + 2f), GuardTaskSystem.GuardTask.Farm);"),
                "농경 → Farm(실시간 루틴 — 저장고 적립 경로 아님, 설계상).");
            Assert.That(src, Does.Contain("SpawnAndAssign(RoleNameEnvoy, new Vector3(_myTerritoryPos.x, 0f, _myTerritoryPos.z - 8f), GuardTaskSystem.GuardTask.Envoy);"),
                "특사 → Envoy(실시간 루틴 — 저장고 적립 경로 아님, 설계상).");
            Assert.That(src, Does.Contain("SpawnAndAssign(RoleNameHunter, new Vector3(_monsterPos.x - 3f, 0f, _monsterPos.z - 2f), GuardTaskSystem.GuardTask.Hunt);"),
                "사냥 → Hunt(일일 원정 — 토끼고기 확률 전리품 → 저장고 적립).");
        }

        // ───────────────────────── ③ 하루 스킵 토글 핀 ─────────────────────────

        [Test]
        public void Panel_DaySkip_RealTimeManagerPathAndAutoLoop()
        {
            var src = System.IO.File.ReadAllText(PanelSrc);
            Assert.That(src, Does.Contain("private const float AutoSkipIntervalSec = 5f;"),
                "자동 반복 간격 상수 — 5초(토글 ON 시 반복).");
            Assert.That(src, Does.Contain("yield return new WaitForSeconds(AutoSkipIntervalSec);"),
                "5초 간격 자동 하루 진행 루프(SkipOnceThenLoop).");
            Assert.That(src, Does.Contain("TimeManager.Instance != null ? TimeManager.Instance : TimeManager.GetOrCreate()"),
                "TimeManager 취득 — 실제 진행 경로 주체(부재 시 GetOrCreate).");
            Assert.That(src, Does.Contain("if (tm.IsDay)"),
                "①낮 중 판정 — IsDay 전이가 OnDayStart 발화의 유일 경로(실측 원인).");
            Assert.That(src, Does.Contain("tm.GameTime += secondsToNight;"),
                "①18:00:01 점프(밤 진입 — OnNightStart 발화).");
            Assert.That(src, Does.Contain("tm.GameTime += delta;"),
                "②다음 날 06:00:01 점프 — IsDay false→true 전이 → OnDayStart 발화(진짜 경로).");
            Assert.That(src, Does.Contain("public static float ComputeNextDayStartTime(float gameTime)"),
                "다음 낮 시작 연산 — 순수 함수(테스트 핀 대상).");
            // [247차] 핀 갱신 — CS0176 수리 반영(IsTimeFrozen은 정적 멤버 → 타입명 TimeManager로 한정 접근)
            Assert.That(src, Does.Contain("if (TimeManager.IsTimeFrozen || tm.IsSleeping)"),
                "시간 동결/수면 중 스킵 보류 — 실제 경로 보호.");
        }

        // ───────────────────────── ④ 프로브 핀 ─────────────────────────

        [Test]
        public void Probe_LogFileAndWarehouseSnapshots()
        {
            var src = System.IO.File.ReadAllText(ProbeSrc);
            Assert.That(src, Does.Contain("public const string ProbeRelPath = \"TestOutput/probe247.log\";"),
                "프로브 출력 경로 — TestOutput/probe247.log(RenderAuditProbe TestOutput 선례).");
            Assert.That(src, Does.Contain("System.IO.File.AppendAllText(ProbeRelPath, sb.ToString());"),
                "사이클 종료 시마다 append 기록.");
            Assert.That(src, Does.Contain("Application.logMessageReceived += HandleLog;"),
                "실측 수집 — Application.logMessageReceived 실시간 캡처(위조 금지 경로).");
            Assert.That(src, Does.Contain("condition.IndexOf(\"[GuardTaskSystem]\", System.StringComparison.Ordinal) < 0"),
                "[GuardTaskSystem] 태그 라인만 버퍼(수확 집계/적립 지점 원문).");
            Assert.That(src, Does.Contain("_before = Snapshot();"),
                "적립 전 스냅샷 — 사이클 개시(IsCycleRunning false→true) 시점 확보.");
            Assert.That(src, Does.Contain("var after = Snapshot();"),
                "적립 후 스냅샷 — 사이클 종료(true→false) 시점 확보.");
            Assert.That(src, Does.Contain("private Dictionary<string, int> Snapshot()"),
                "스냅샷 수집기 — WarehouseSystem.GetItems(방어적 복사) 품목별 집계.");
        }

        // ───────────────────────── ⑤ 적립 경로 무변경 핀 ─────────────────────────

        [Test]
        public void GuardTaskSystem_WarehouseAddItem_ExistingPathUnchanged()
        {
            var src = System.IO.File.ReadAllText(GtsSrc);
            Assert.That(src, Does.Contain("private void CommitExpeditionYields(List<ExpeditionJob> jobs, out int committedKinds, out int committedCount)"),
                "수확 적립 진입 — CommitExpeditionYields 기존 서명 무변경.");
            Assert.That(src, Does.Contain("bool ok = ws.AddItem(tKv.Key, item, count);"),
                "적립 경로 — WarehouseSystem.AddItem(영지 키, 품목당 1회) 기존 경로 그대로.");
            Assert.That(src, Does.Contain("const string LogTag = \"[GuardTaskSystem]\";"),
                "로그 태그 — 프로브가 캡처하는 [GuardTaskSystem] 접두 무변경.");
            Assert.That(src, Does.Contain("public bool IsCycleRunning => _cycleRoutine != null;"),
                "사이클 진행 조회 — 프로브 전/후 스냅샷 트리거 공개 API 무변경.");
        }
    }
}
