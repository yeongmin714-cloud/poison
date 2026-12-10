using NUnit.Framework;
using UnityEngine;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [269차] 은신 장비 피드 리스캔 + 비네트/파티클 철수 + V 홀드 막기 쇼크웨이브 + 폭탄 아이콘 소멸 — 소스핀 1파일.
    /// 소스 스캔 방식(문자열 계약 — ShockwaveWhiteTint264Tests 선례, File.ReadAllText 소스 어서션).
    /// 컴파일/실행 금지(부모 배치 — compile_test.sh 부모 전담). 커밋/add 금지(구현 서브 정책).
    /// NUnit 함정 준수: 제약식‖bool 혼용 금지(261차 CS0019) — 문자열/인덱스 계약만 사용.
    /// 핀 목록: ①은신 피드 리스캔(정의/Update 호출/상수/ContainsKey 가드/ON 분기 null 리셋) ②비네트+OnGUI 철수 0건
    /// ③클록 파티클 경로 철수 0건 ④V 홀드 추적+NotifyBlockImpact 지면 링(본체/큐)+폴백+포즈 재트리거
    /// ⑤PlayerHealth 리플렉션 통보(정의+호출 2곳+캐시) ⑥소진 폭탄 아이콘 소멸 ⑦EditMode 행동 무예외/무링.
    /// [272차] 핀 진화 — V홀드 제거 3건 승계: NotifyBlockImpact 무동작 계약(시그니처 존속·본문 return·쿨다운 상수/큐 링 호출 부재)+개방 큐 링 2건 제거계약.
    /// </summary>
    public class Round269StealthParryHotbarTests
    {
        private static string Read(string path) => System.IO.File.ReadAllText(path);

        /// <summary>ExtractMethod(ShockwaveWhiteTint264Tests 선례) — 시그니처부터 균형 중괄호 끝까지 발췌.</summary>
        private static string ExtractMethod(string source, string signature)
        {
            int methodStart = source.IndexOf(signature, System.StringComparison.Ordinal);
            Assert.That(methodStart, Is.GreaterThanOrEqualTo(0), "Expected live method was not found: " + signature);

            int bodyStart = source.IndexOf('{', methodStart);
            Assert.That(bodyStart, Is.GreaterThanOrEqualTo(0), "Expected method body was not found: " + signature);

            int depth = 0;
            for (int i = bodyStart; i < source.Length; i++)
            {
                if (source[i] == '{') depth++;
                else if (source[i] == '}' && --depth == 0)
                    return source.Substring(methodStart, i - methodStart + 1);
            }

            Assert.Fail("Unterminated method body: " + signature);
            return string.Empty;
        }

        /// <summary>토큰 발생 횟수 카운트(0건 계약 — 철수 핀용).</summary>
        private static int CountOccurrences(string source, string token)
        {
            int count = 0;
            int i = 0;
            while ((i = source.IndexOf(token, i, System.StringComparison.Ordinal)) >= 0)
            {
                count++;
                i += token.Length;
            }
            return count;
        }

        // ===== 핀A1 — 은신 장비 피드: 리스캔 정의 + Update 내 주기 호출 + 상수 =====
        [Test]
        public void PinA1_FeedRescanDefinitionAndPeriodicCall()
        {
            string stealth = Read("Assets/Scripts/Systems/StealthSystem.cs");

            Assert.That(stealth, Does.Contain("private void RescanFeedCacheForNewAttach()"),
                "[269차 A] 은신 피드 리스캔 메서드 정의 존재(은신 도중 부착된 신규 장비 머티리얼까지 피드 적용).");
            Assert.That(stealth, Does.Contain("private const float FeedRescanInterval = 0.6f;"),
                "[269차 A] 리스캔 주기 상수 존재(스펙 0.5~1.0s 범위 — 0.6s 실측).");

            string updateBody = ExtractMethod(stealth, "private void Update()");
            Assert.That(updateBody, Does.Contain("RescanFeedCacheForNewAttach();"),
                "[269차 A] Update 내 리스캔 호출 배선 — 은신 유지 중 주기 실행.");
            Assert.That(updateBody, Does.Contain("if (_feedRescanTimer >= FeedRescanInterval)"),
                "[269차 A] 리스캔 주기 게이트 존재 — 매 프레임 전수 재수집 방지(타이머 스로틀).");
            Assert.That(updateBody, Does.Contain("if (_isStealthed)"),
                "[269차 A] 리스캔은 은신 유지 중에만 게이트 — 비은신 프레임 무영향.");
        }

        // ===== 핀A2 — 캡처 맵 ContainsKey 가드 + ToggleStealth ON 분기 캐시 null 리셋 2행 =====
        [Test]
        public void PinA2_ContainsKeyGuardAndStealthOnCacheReset()
        {
            string stealth = Read("Assets/Scripts/Systems/StealthSystem.cs");

            Assert.That(stealth, Does.Contain("if (!_feedOrigBase.ContainsKey(mat))"),
                "[269차 A] 원본색 캡처 맵 ContainsKey 가드 — 재캡처 덮어쓰기 방지(기존 원본색 보존).");
            Assert.That(stealth, Does.Contain("if (!_feedOrigColor.ContainsKey(mat))"),
                "[269차 A] 원본 컬러 캡처 맵 ContainsKey 가드 — 동일 머티리얼 중복 캡처 방지.");

            string toggleBody = ExtractMethod(stealth, "public void ToggleStealth()");
            Assert.That(toggleBody, Does.Contain("if (_isStealthed)"),
                "[269차 A] ToggleStealth ON 진입 분기 존재.");
            Assert.That(toggleBody, Does.Contain("_feedRenderers = null;"),
                "[269차 A] ON 분기 캐시 null 리셋 1행 — 첫 토글 이후 부착 장비도 피드 대상에 포함.");
            Assert.That(toggleBody, Does.Contain("_feedMaterials = null;"),
                "[269차 A] ON 분기 캐시 null 리셋 2행 — 강제 해제(복원 경로)는 재수집하지 않음.");
        }

        // ===== 핀B — 비네트 철수: OnGUI 드로잉/비네트 토큰 0건(대소문자 무시 — 사전 grep 실측) =====
        [Test]
        public void PinB_VignetteAndOnGuiFullyRetired()
        {
            string stealth = Read("Assets/Scripts/Systems/StealthSystem.cs");

            Assert.That(CountOccurrences(stealth, "OnGUI"), Is.EqualTo(0),
                "[269차 B] OnGUI 비네트 드로잉 철수 — 소스 내 OnGUI 토큰 0건(즉시모드 GUI 잔존 금지).");
            Assert.That(stealth.ToLowerInvariant(), Does.Not.Contain("vignette"),
                "[269차 B] 비네트 철수 — 대소문자 무시 vignette 토큰 0건(Vignette 등 변형 포함, 폐기 주석 리터럴 오염 금지).");
        }

        // ===== 핀C — 은신 초록 파티클 철수: 파티클 생성 경로 토큰 0건(사전 grep 실측) =====
        [Test]
        public void PinC_CloakParticleSpawnPathsRetired()
        {
            string cloak = Read("Assets/Scripts/Systems/StealthCloakFX.cs");

            Assert.That(CountOccurrences(cloak, "ParticleSystem"), Is.EqualTo(0),
                "[269차 C] 파티클 생성 경로 전부 철수 — ParticleSystem 토큰 0건(프리팹 인스턴스/절차 파티클 부재).");
            Assert.That(CountOccurrences(cloak, "Resources.Load<GameObject>"), Is.EqualTo(0),
                "[269차 C] 프리팹 파티클 로드 철수 — Resources.Load<GameObject> 토큰 0건(디스크 에셋은 비수정, 런타임 경로만 변경).");

            // 유지 계약 보조핀 — SFX 루프/재안착은 철수 대상 아님(스펙 수리 요구 3).
            Assert.That(cloak, Does.Contain("AttachLoopSfx"),
                "[269차 C] SFX 루프 유지 — 파티클 철수와 무관하게 은신 루프 사운드 존속.");
        }

        // ===== 핀D1 — V 홀드 추적: 필드 + 키 이탈 폴링 + 포즈 재트리거(Update 배선) =====
        [Test]
        public void PinD1_HoldTrackingAndPoseRetriggerWiring()
        {
            string combat = Read("Assets/Scripts/Systems/PlayerCombat.cs");

            Assert.That(combat, Does.Contain("private bool _parryHoldActive;"),
                "[269차 D1] V 홀드 플래그 필드 존재(눌림 프레임 → ON, 이탈 폴링 → OFF).");
            Assert.That(combat, Does.Contain("private float _nextParryPoseRetriggerTime;"),
                "[269차 D2] 홀드 중 Parry 포즈 재트리거 스로틀 필드 존재.");

            string updateBody = ExtractMethod(combat, "private void Update()");
            Assert.That(updateBody, Does.Contain("!heldKey.isPressed"),
                "[269차 D1] 키 이탈 폴링 블록 — isPressed 토큰 판정(홀드 중 UI 호버로 플래그 고착 방지).");
            Assert.That(updateBody, Does.Contain("_parryHoldActive = false;"),
                "[269차 D1] 키 이탈 → 홀드 OFF 배선(개방된 창은 기존 위계대로 자연 만료).");
            Assert.That(updateBody, Does.Contain("_parryHoldActive = true;"),
                "[269차 D1] 눌림 프레임 → 홀드 ON(탭/홀드 공통 — 기존 0.45s 창 개방 로직 무수정).");
            Assert.That(updateBody, Does.Contain("_nextParryPoseRetriggerTime = Time.unscaledTime + ParryWindow;"),
                "[269차 D2] 홀드 중 블록 자세 지속 — 창 만료 후 재트리거 스로틀 갱신 배선(방패 들기 포즈 유지).");
        }

        // ===== 핀D2 — NotifyBlockImpact 무동작 계약: 시그니처 존속 + 본문 return + 발화부/쿨다운 상수 부재 =====
        [Test]
        public void PinD2_NotifyBlockImpactDefinitionAndBlockRing()
        {
            string combat = Read("Assets/Scripts/Systems/PlayerCombat.cs");

            Assert.That(combat, Does.Contain("public void NotifyBlockImpact()"),
                "[272차] 시그니처 존속 — PlayerHealth 리플렉션 호출점 유지(PinD4 통과 전제, 발화부만 철수).");

            string body = ExtractMethod(combat, "public void NotifyBlockImpact()");
            Assert.That(body, Does.Contain("return;"),
                "[272차] 본문 early-return — 홀드 가드·[269차 D5] 0.25s 스팸 가드·EditMode 게이트·지면 Small 링+절차 폴백 전부 철수(무동작 계약).");
            Assert.That(combat, Does.Not.Contain("private const float BlockImpactFxCooldown"),
                "[272차] [269차 D5] 쿨다운 상수 선언 부재(선언부 접두 매칭 — [272차] 철수 주석 내 토큰 잔존분 오탐 방지).");
            Assert.That(combat, Does.Not.Contain("TrySpawnParryShockwave(cueGround, false)"),
                "[272차] 개방 큐 링 팩 스폰 호출 부재(풀문자열 — [272차] 철수 주석 내 무공백 표기와 구분).");
        }

        // ===== 핀D3 — 개방 큐 링 제거계약 + 등급 판정/흡수 로직 불변 =====
        [Test]
        public void PinD3_CueRingReplacedAndGradeAbsorbLogicInvariant()
        {
            string combat = Read("Assets/Scripts/Systems/PlayerCombat.cs");
            string health = Read("Assets/Scripts/Core/PlayerHealth.cs");

            Assert.That(combat, Does.Not.Contain("ShockwaveRingFX.TrySpawnParryShockwave(cueGround, false)"),
                "[272차] 개방 큐 링 팩 스폰 호출 부재 — [269차 D4] 교체 블록 전면 제거(V홀드 제거 3건, PlayerCombat L680~683 철수 주석 근거).");
            Assert.That(combat, Does.Not.Contain("ShockwaveRingFX.Spawn(cueP, 0.8f"),
                "[272차] 큐 링 절차 Spawn 폴백 부재 — 개방 피드백은 림 부착·맥동(AttachParryGuardRim·UpdateParryGuardRim)으로 승계.");
            Assert.That(combat, Does.Contain("internal static ParryGrade EvaluateParryGrade(float elapsed)"),
                "[269차 D] 등급 판정 로직 불변 핀 — EvaluateParryGrade 정의 존속(기존 0.45s 창·등급 판정 무수정).");
            Assert.That(health, Does.Contain("private bool TryParryReflection()"),
                "[269차 D] 피해 흡수 경로 불변 핀 — TryParryReflection 리플렉션 패턴 존속(Core→Systems 제약 준용).");
        }

        // ===== 핀D4 — PlayerHealth 리플렉션 통보: 정의 + 호출 2곳 + MethodInfo 캐시 =====
        [Test]
        public void PinD4_PlayerHealthHoldImpactReflectionWiring()
        {
            string health = Read("Assets/Scripts/Core/PlayerHealth.cs");

            Assert.That(health, Does.Contain("private void NotifyHoldBlockImpactReflection()"),
                "[269차 D3] 홀드 막기 피격 통보 메서드 정의 — 리플렉션 경유(TryParryReflection 동일 패턴).");
            Assert.That(CountOccurrences(health, "NotifyHoldBlockImpactReflection();"), Is.EqualTo(2),
                "[269차 D3] 통보 호출 2곳 — 패링 가능/비패링 타입 피격 경로 모두에서 발화(피격마다 쇼크웨이브).");
            Assert.That(health, Does.Contain("private static System.Reflection.MethodInfo _notifyBlockImpactCache;"),
                "[269차 D] MethodInfo 캐시 필드 — 리플렉션 조회 1회 한정(TryParry 캐시 선례).");
        }

        // ===== 핀E — 소진 폭탄 아이콘 소멸: 분기 존재 + 분기 내 아이콘/수량/등급 소멸(전체 파일 소스 어서션 — 176차 스코프 오판 회피) =====
        [Test]
        public void PinE_ConsumedBombSlotIconWiped()
        {
            string hotbar = Read("Assets/Scripts/UI/Toolkit/HotbarUIUTK.cs");

            int branchIdx = hotbar.IndexOf("if (IsBombItem(item) && GetInventoryCount(itemId) == 0)", System.StringComparison.Ordinal);
            Assert.That(branchIdx, Is.GreaterThanOrEqualTo(0),
                "[269차 E] 소진 폭탄 분기 존재 — 폭탄(isBomb)이고 인벤 수량 0이면 정적 정의 폴백 차단.");

            // ExtractMethod 대신 전체 파일 인덱스 슬라이스 — 분기 내 소멸 처리 3행+return 핀(176차 스코프 오판 회피).
            string branchSlice = hotbar.Substring(branchIdx, System.Math.Min(240, hotbar.Length - branchIdx));
            Assert.That(branchSlice, Does.Contain("slot.SetIcon(null);"),
                "[269차 E] 분기 내 아이콘 소멸 — SetIcon(null)(아이콘 잔존 결함 수리 본체).");
            Assert.That(branchSlice, Does.Contain("slot.SetCount(0);"),
                "[269차 E] 분기 내 수량 0 표기 — 카운트 잔존 방지.");
            Assert.That(branchSlice, Does.Contain("slot.SetRank(\"common\");"),
                "[269차 E] 분기 내 등급 리셋 — 등급 표기 잔존 방지.");
            Assert.That(branchSlice, Does.Contain("return;"),
                "[269차 E] 정적 정의 폴백 조기 차단 — GetItemById 폴백으로 아이콘 재설정되는 경로 원단.");
        }

        // ===== 행동 — EditMode에서 NotifyBlockImpact 호출 무예외 + 링 스폰 없음(구조/리플렉션 판정) =====
        [Test]
        public void Behavior_NotifyBlockImpactEditModeNoThrowNoRing()
        {
            if (Application.isPlaying)
                Assert.Ignore("[269차 D] EditMode 전용 행동 테스트 — 플레이 모드에서는 스킵.");

            // 링 스폰 없음 판정의 구조적 근거(소스) — 무동작 본문 early-return(PinD2와 독립 재확인).
            string combat = Read("Assets/Scripts/Systems/PlayerCombat.cs");
            string body = ExtractMethod(combat, "public void NotifyBlockImpact()");
            Assert.That(body, Does.Contain("return;"),
                "[272차] 무동작 본문 — 조기 반환 경로 확정 → 링 스폰 없음 판정(구 \"if (!_parryHoldActive) return;\" 홀드 가드 조건부 반환 폐기).");

            // Awake 미호출 함정 회피 — NotifyBlockImpact는 Instance/ Awake 의존 없는 인스턴스 메서드라 안전.
            var go = new GameObject("R269_NotifyBlockImpactProbe");
            try
            {
                var combatComp = go.AddComponent<ProjectName.Systems.PlayerCombat>();
                Assert.DoesNotThrow(() => combatComp.NotifyBlockImpact(),
                    "[269차 D] EditMode 행동 계약 — NotifyBlockImpact 호출 무예외(FX 전용, 피해 처리 무영향).");

                var holdField = typeof(ProjectName.Systems.PlayerCombat).GetField("_parryHoldActive",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                Assert.That(holdField, Is.Not.Null,
                    "[269차 D] 홀드 플래그 필드 리플렉션 접근 가능(NonPublic 인스턴스).");
                Assert.That(holdField.GetValue(combatComp), Is.False,
                    "[269차 D] 신규 컴포넌트 홀드=false 실측 — 조기 반환 경로 확정 → 링 스폰 없음 판정.");
            }
            finally
            {
                Object.DestroyImmediate(go);   // GameObject null 파괴 finally — 에디터 씬 오염 방지.
            }
        }
    }
}
