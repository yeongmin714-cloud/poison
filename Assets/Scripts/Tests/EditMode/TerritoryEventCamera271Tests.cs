using NUnit.Framework;
using ProjectName.Systems;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [271차 Phase B/C] 영지 이벤트 카메라 시스템 TerritoryEventCameraSystem + WarMarchSimulation 훅 회귀.
    /// 문장 생성 순수 함수 3케이스(직접 실행) + Begin/End 상태 전환 소스핀 4건 + 멱등 가드 핀
    /// (런타임 카메라 개방은 PlayMode 의존 — EventVideoPanel271Tests 소스계약 핀 선례 준용).
    /// [271차 후속] 패널 배선 소스핀 3건은 리플렉션 브리지 승계에 맞춰 진화
    /// (직접 호출 문자열 EventVideoPanelUTK.Show/Close/Instance.IsOpen 폐지 → _showMethodCache/_closeCache/_setFeedCache/_tickCache/GetPanelBool 토큰).
    /// 원장: docs/271_EVENT_FIGMA_SPEC.md §1.3(데이터 매핑)·§3(구현 규약).
    /// </summary>
    public class TerritoryEventCamera271Tests
    {
        private const string SystemSource = "Assets/Scripts/Systems/TerritoryEventCameraSystem.cs";
        private const string MarchSource = "Assets/Scripts/Systems/WarMarchSimulation.cs";
        private const string PanelSource = "Assets/Scripts/UI/Toolkit/EventVideoPanelUTK.cs";   // [271차] ShowSimple 오버로드 존재 핀 대상

        // ── (1) 문장 생성 순수 함수 케이스 3건 ──
        [Test]
        public void BuildLocationLabel_WithZoneAndFallback()
        {
            // "{영지명} · {방어선/성문}" — zone 데이터 존재 시
            Assert.That(TerritoryEventCameraSystem.BuildLocationLabel("동쪽 초원지대", "북부 성문"),
                Is.EqualTo("동쪽 초원지대 · 북부 성문"));
            // 데이터 부재 시 영지명만(스펙 §1.3)
            Assert.That(TerritoryEventCameraSystem.BuildLocationLabel("동쪽 초원지대"),
                Is.EqualTo("동쪽 초원지대"));
            Assert.That(TerritoryEventCameraSystem.BuildLocationLabel(null, "성문"),
                Is.EqualTo("알 수 없는 영지 · 성문"));
            Assert.That(TerritoryEventCameraSystem.BuildLocationLabel("  "), Is.EqualTo("알 수 없는 영지"));
        }

        [Test]
        public void BuildTitle_LocationSuffix()
        {
            // "{위치}에 적군 출현" — 예: "북부 성문에 적군 출현"(스펙 §1.2)
            Assert.That(TerritoryEventCameraSystem.BuildTitle("동쪽 초원지대 · 북부 성문"),
                Is.EqualTo("동쪽 초원지대 · 북부 성문에 적군 출현"));
            Assert.That(TerritoryEventCameraSystem.BuildTitle(null), Is.EqualTo("영지에 적군 출현"));
        }

        [Test]
        public void BuildDescription_DefenderVsAttackerCounts()
        {
            Assert.That(TerritoryEventCameraSystem.BuildDescription(5, 20),
                Is.EqualTo("방어 병사 5명이 공격군 20명과 교전 중입니다. 수비를 지원하세요."));
            Assert.That(TerritoryEventCameraSystem.BuildDescription(1, 0),
                Is.EqualTo("방어 병사 1명이 공격군 0명과 교전 중입니다. 수비를 지원하세요."));
            Assert.That(TerritoryEventCameraSystem.BuildDescription(-3, -7),
                Is.EqualTo("방어 병사 0명이 공격군 0명과 교전 중입니다. 수비를 지원하세요."));   // 음수 클램프
        }

        // ── (2) Begin/End 상태 전환 소스핀 4건 ──
        [Test]
        public void BeginEntryAndCameraTokens_SourcePin()
        {
            string src = System.IO.File.ReadAllText(SystemSource);
            Assert.That(src, Does.Contain("public static void Begin(Transform followTarget, string locationLabel, string title, string description, float durationSeconds)"),
                "진입점 시그니처(지시서 계약)");
            Assert.That(src, Does.Contain("RtWidth = 560"), "RT 560(장면 280 2배 — §1.3)");
            Assert.That(src, Does.Contain("RtHeight = 428"), "RT 428(장면 214 2배 — §1.3)");
            Assert.That(src, Does.Contain("system._cam.targetTexture = system._rt"), "카메라 → RT 배선");
            Assert.That(src, Does.Contain("Camera.main.depth + 10"), "depth 우선(메인 카메라와 별개)");
            Assert.That(src, Does.Not.Contain("AddComponent<AudioListener>"), "AudioListener 없음(계약)");
            Assert.That(src, Does.Contain("0x0B, 0x0E, 0x14"), "클리어 색 #0B0E14(장면 배경 톤)");
        }

        [Test]
        public void EndTeardownStateTransition_SourcePin()
        {
            string src = System.IO.File.ReadAllText(SystemSource);
            Assert.That(src, Does.Contain("public static void End()"), "End 진입점");
            Assert.That(src, Does.Contain("_active = null;"), "End → 활성 상태 해제(상태 전환)");
            // [271차 진화] 리플렉션 브리지 승계 — 직접 호출 "EventVideoPanelUTK.Close();" 폐지(asmdef 단방향 계약, 구현 무결).
            Assert.That(src, Does.Contain("_closeCache = panelType.GetMethod(\"Close\"").And.Contain("_closeCache.Invoke(null, null);"),
                "패널 Close(§3 — 종료 시 패널 닫힘) — [271차] 리플렉션 브리지 승계(_closeCache GetMethod/Invoke)");
            Assert.That(src, Does.Contain("system._rt.Release();"), "RT Release(카메라/RT 파괴 — §3)");
            Assert.That(src, Does.Contain("Destroy(system.gameObject);"), "임시 카메라 파괴(§3)");
            Assert.That(src, Does.Contain("if (system == null) return;"), "End 멱등 — 활성 없으면 무연산");
            Assert.That(src, Does.Contain("private void OnDestroy()"), "파괴 경로 안전망(RT 누수 방지)");
        }

        [Test]
        public void FollowFramingAndFallback_SourcePin()
        {
            string src = System.IO.File.ReadAllText(SystemSource);
            Assert.That(src, Does.Contain("CamBackMin = 4f"), "후방 오프셋 하한 4m(§1.3)");
            Assert.That(src, Does.Contain("CamBackMax = 6f"), "후방 오프셋 상한 6m(§1.3)");
            Assert.That(src, Does.Contain("transform.LookAt(focus + Vector3.up * FocusLift);"), "대상 중심 응시");
            Assert.That(src, Does.Contain("private void RecoverTargetOrFreeze()"), "대상 소실 폴백 진입점");
            Assert.That(src, Does.Contain("_recoveryTried = true;"), "교전 클러스터 재탐색 1회 가드");
            Assert.That(src, Does.Contain("Physics.OverlapSphere(_frozenPos, RecoveryRadius)"), "교전 클러스터 재탐색");
            Assert.That(src, Does.Contain("transform.position = _frozenPos;"), "재탐색 실패 시 고정 위치 유지");
        }

        [Test]
        public void PanelWiringAndTick_SourcePin()
        {
            string src = System.IO.File.ReadAllText(SystemSource);
            // [271차 진화] 리플렉션 브리지 승계 — 직접 호출 Show/SetFeed/TickProgress 문자열 폐지(asmdef 단방향 계약, 구현 무결).
            Assert.That(src, Does.Contain("GetMethod(\"ShowSimple\"").And.Contain("_showMethodCache.Invoke(null, new object[]"),
                "패널 Show 배선 — [271차] 리플렉션 브리지 승계(ShowSimple — strings+RT+float)");
            Assert.That(src, Does.Contain("_setFeedCache.Invoke(instance, new object[] { system._rt });"),
                "SetFeed(rt) 실시간 피드 배선 — [271차] 리플렉션 브리지 승계");
            Assert.That(src, Does.Contain("_tickCache.Invoke(panel, new object[] { _elapsed, _duration });"),
                "경과 TickProgress(§1.3 — 이벤트 경과 시간) — [271차] 리플렉션 브리지 승계");
            // [271차] 패널측 ShowSimple 오버로드 존재 핀 — 브리지 대상 진입점 실측(grep 기준)
            Assert.That(System.IO.File.ReadAllText(PanelSource),
                Does.Contain("public static void ShowSimple(string locationLabel, string typeName, string title, string description,"),
                "패널 ShowSimple 오버로드 존재 — [271차] 리플렉션 브리지 승계 대응 진입점");
            Assert.That(src, Does.Contain("TypeName = \"영지 방어\""), "유형 칩 '영지 방어'(§1.3)");
            Assert.That(src, Does.Contain("if (_elapsed >= _duration) End();"), "이벤트 지속 중에만 활성(§3 성능)");
        }

        // ── (3) 멱등 가드 핀 — 단일 채널(동시 1건) + WSM 훅 1회 트리거 ──
        [Test]
        public void SingleChannelIdempotentGuard_SourcePin()
        {
            string sys = System.IO.File.ReadAllText(SystemSource);
            Assert.That(sys, Does.Contain("public static bool IsRunning => _active != null;"), "단일 채널 상태 노출");
            Assert.That(sys, Does.Contain("if (_active != null)"), "Begin 활성 이벤트 가드(동시 1건)");
            // [271차 진화] 리플렉션 브리지 승계 — 직접 "EventVideoPanelUTK.Instance.IsOpen" 폐지(asmdef 단방향 계약, 구현 무결).
            Assert.That(sys, Does.Contain("GetPanelBool(panel, \"IsOpen\", ref _isOpenPropCache)"),
                "패널 개방 중 가드(다른 이벤트) — [271차] 리플렉션 브리지 승계(GetPanelBool IsOpen 판독)");
            Assert.That(sys, Does.Contain("\"[271.EventCamera] \" + IgnoreLog"), "신규 이벤트 무시 로그 1행(단일 채널 계약)");

            string march = System.IO.File.ReadAllText(MarchSource);
            Assert.That(march, Does.Contain("private bool _territoryEventStarted;"), "행진당 트리거 1회 가드 필드");
            Assert.That(march, Does.Contain("if (_territoryEventStarted) return;"), "멱등 가드 — 재트리거 무시");
            Assert.That(march, Does.Contain("TerritoryOwnership.PlayerOwned"), "내 영지 판별(PlayerOwned 실측 어휘)");
            Assert.That(march, Does.Contain("TerritoryEventCameraSystem.Begin("), "Begin 배선");
            Assert.That(march, Does.Contain("TerritoryEventCameraSystem.End();"), "정리 시점 End 배선(Release)");
            Assert.That(march, Does.Contain("catch (System.Exception ex271)"), "훅 try-catch 격리(전투 흐름 무영향)");
        }

        // ── (4) WSM 기존 계약 무손상 — 기존 테스트 참조 문자열 보존 ──
        [Test]
        public void WarMarchExistingContractStrings_Intact()
        {
            string march = System.IO.File.ReadAllText(MarchSource);
            Assert.That(march, Does.Contain("public static bool TryStartMarch"), "기존 진입점 보존");
            Assert.That(march, Does.Contain("public static int ResolveAttackForce"), "기존 순수 함수 보존(WarMarchAttackForceTests 참조)");
            Assert.That(march, Does.Contain("public static List<string> SelectRosterAttackerIds"), "기존 순수 함수 보존(동일)");
            Assert.That(march, Does.Contain("private void ResolveBattleOutcome()"), "승패 판정 보존([55차])");
            Assert.That(march, Does.Contain("private const float HOLD_DURATION = 1.6f;"), "HOLD 1.6s 보존");
        }
    }
}
