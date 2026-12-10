using NUnit.Framework;
using UnityEngine;
using ProjectName.Systems.Animation.Procedural;
using ProjectName.Systems.Animation.Procedural.Locomotion;
using ProjectName.Systems.Animation.Procedural.Actions;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [6.13 확장] 절차 모듈 디스패치 계약 테스트 — 기타 6종(spider/poison_snake/slime/bat/crow/clam 계열).
    ///  ① CreatureLocomotionRouter 매핑 단일 소스 — def.id → 모듈 종별 고정
    ///  ② CreatureLocomotionMath 수식 경계/계약 — NaN 금지, 위상 간격, 부피보존, 순환 연속
    ///  ③ CreatureAttackMath 러지 궤적 — 경계 연속성, 최대/최소, 타격 모먼트 창
    ///  ④ SpecialCreatureAnimator 컴포넌트 public 계약 — AddComponent + API 무예외(리플렉션 금지)
    /// Play 모드 실동작 검증은 사용자 게이트 — EditMode는 수식 계약 + public API 계약만.
    /// </summary>
    public class SpecialCreatureModuleDispatchTests
    {
        // ══════════════════ ① Router 매핑 ══════════════════

        [Test]
        public void Router_SpiderFamily_ResolveToCrawl()
        {
            Assert.That(CreatureLocomotionRouter.Resolve("spider"), Is.EqualTo(CreatureLocoModule.Crawl));
            Assert.That(CreatureLocomotionRouter.Resolve("ice_spider"), Is.EqualTo(CreatureLocoModule.Crawl));
        }

        [Test]
        public void Router_SnakeFamily_ResolveToSlither()
        {
            Assert.That(CreatureLocomotionRouter.Resolve("poison_snake"), Is.EqualTo(CreatureLocoModule.Slither));
            Assert.That(CreatureLocomotionRouter.Resolve("cobra"), Is.EqualTo(CreatureLocoModule.Slither));
        }

        [Test]
        public void Router_SlimeFamily_ResolveToBlob()
        {
            Assert.That(CreatureLocomotionRouter.Resolve("slime"), Is.EqualTo(CreatureLocoModule.Blob));
        }

        [Test]
        public void Router_FlyingFamily_ResolveToFlap()
        {
            Assert.That(CreatureLocomotionRouter.Resolve("bat"), Is.EqualTo(CreatureLocoModule.Flap));
            Assert.That(CreatureLocomotionRouter.Resolve("crow"), Is.EqualTo(CreatureLocoModule.Flap));
        }

        [Test]
        public void Router_ClamFamily_ResolveToClam()
        {
            Assert.That(CreatureLocomotionRouter.Resolve("clam"), Is.EqualTo(CreatureLocoModule.Clam));
            Assert.That(CreatureLocomotionRouter.Resolve("deep_clam"), Is.EqualTo(CreatureLocoModule.Clam));
        }

        [Test]
        public void Router_UnregisteredIds_ResolveToNone()
        {
            Assert.That(CreatureLocomotionRouter.Resolve("wolf"), Is.EqualTo(CreatureLocoModule.None));
            Assert.That(CreatureLocomotionRouter.Resolve(""), Is.EqualTo(CreatureLocoModule.None));
        }

        // ══════════════════ ② CreatureLocomotionMath 수식 계약 ══════════════════

        [Test]
        public void CrawlLegPhaseDeg_ZeroLegCount_ReturnsFinite_NoNaN()
        {
            // legCount=0(또는 1) → half 클램프 방어 — NaN 금지 계약
            for (int legCount = 0; legCount <= 1; legCount++)
            {
                for (int legIndex = 0; legIndex <= 2; legIndex++)
                {
                    float a = CreatureLocomotionMath.CrawlLegPhaseDeg(legIndex, legCount, 0.3f, 5f, 14f);
                    Assert.That(a, Is.Not.NaN, $"legCount={legCount}, legIndex={legIndex} — 유한값 계약");
                }
            }
        }

        [Test]
        public void CrawlLegPhaseDeg_SixLegs_SameSideAdjacentPhaseGap_IsOneThirdCycle()
        {
            // legCount=6 → 한쪽 3다리가 1/3 사이클 간격 — 같은쪽 인접 다리(i+2)는 뒤따라가므로
            // A(i+2, p) == A(i, p + 1/3)가 정확히 성립해야 한다(모듈 위상 구조 고정).
            const float phase = 0.37f, freq = 5f, amp = 14f;
            float leg2 = CreatureLocomotionMath.CrawlLegPhaseDeg(2, 6, phase, freq, amp);
            float leg4 = CreatureLocomotionMath.CrawlLegPhaseDeg(4, 6, phase, freq, amp);
            float leg0AtPlus13 = CreatureLocomotionMath.CrawlLegPhaseDeg(0, 6, phase + 1f / 3f, freq, amp);
            float leg0AtPlus23 = CreatureLocomotionMath.CrawlLegPhaseDeg(0, 6, phase + 2f / 3f, freq, amp);
            Assert.That(leg2, Is.EqualTo(leg0AtPlus13).Within(1e-4f), "6다리 같은쪽 인접 위상 간격 = 1/3 사이클");
            Assert.That(leg4, Is.EqualTo(leg0AtPlus23).Within(1e-4f), "6다리 같은쪽 2순위 위상 간격 = 2/3 사이클");
        }

        [Test]
        public void CrawlLegPhaseDeg_EightLegs_SameSideAdjacentPhaseGap_IsOneQuarterCycle()
        {
            // legCount=8 → 한쪽 4다리가 1/4 사이클 간격 — A(i+2, p) == A(i, p + 1/4).
            const float phase = 0.62f, freq = 5f, amp = 14f;
            float leg2 = CreatureLocomotionMath.CrawlLegPhaseDeg(2, 8, phase, freq, amp);
            float leg6 = CreatureLocomotionMath.CrawlLegPhaseDeg(6, 8, phase, freq, amp);
            float leg0AtPlus14 = CreatureLocomotionMath.CrawlLegPhaseDeg(0, 8, phase + 0.25f, freq, amp);
            float leg0AtPlus34 = CreatureLocomotionMath.CrawlLegPhaseDeg(0, 8, phase + 0.75f, freq, amp);
            Assert.That(leg2, Is.EqualTo(leg0AtPlus14).Within(1e-4f), "8다리 같은쪽 인접 위상 간격 = 1/4 사이클");
            Assert.That(leg6, Is.EqualTo(leg0AtPlus34).Within(1e-4f), "8다리 같은쪽 3순위 위상 간격 = 3/4 사이클");
        }

        [Test]
        public void BlobScaleY_ZeroAmp_IsAlwaysNeutral()
        {
            // amp=0 → 스케일 y는 항상 1(중립) — 진폭 무시 계약
            foreach (float phase in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f, 2.7f })
            {
                float sy = CreatureLocomotionMath.BlobScaleY(phase, 2.2f, 0f);
                Assert.That(sy, Is.EqualTo(1f).Within(1e-5f), $"phase={phase} — amp=0 중립 스케일");
            }
        }

        [Test]
        public void BlobXZScaleY_IsVolumePreservingInverseSqrt()
        {
            // 구현 정의(부피 보존): xz 배율 = 1/√sy(하한 0.1 클램프) — 관계 고정.
            for (int i = 0; i <= 20; i++)
            {
                float phase = i / 20f;
                float sy = CreatureLocomotionMath.BlobScaleY(phase, 2.2f, 0.1f); // 0.9..1.1
                float sxz = CreatureLocomotionMath.BlobXZScaleY(sy);
                Assert.That(sxz, Is.EqualTo(1f / Mathf.Sqrt(sy)).Within(1e-5f),
                    $"phase={phase} — BlobXZScaleY = 1/√sy 부피보존 정의");
            }
        }

        // ══════════════════ ③ CreatureAttackMath 러지 궤적 계약 ══════════════════

        [Test]
        public void AttackDuration_Constants_Pinned()
        {
            // 지시서 계약: TotalDuration=0.8(ProceduralAnimStateMachine Attack 상태와 동일), 창 상수 고정
            Assert.That(CreatureAttackMath.TotalDuration, Is.EqualTo(0.8f));
            Assert.That(CreatureAttackMath.ChargeEnd, Is.EqualTo(0.25f));
            Assert.That(CreatureAttackMath.SwingEnd, Is.EqualTo(0.6875f));
        }

        [Test]
        public void LungeForward_BoundaryContinuity_NoJumps()
        {
            // Charge/Swing/Recovery 경계(phase 0, 0.25, 0.6875, 1)에서 ±1e-4 좌우 값 차 < 1e-3 — 연속성 계약
            float[] boundaries = { 0f, CreatureAttackMath.ChargeEnd, CreatureAttackMath.SwingEnd, 1f };
            foreach (float b in boundaries)
            {
                float before = CreatureAttackMath.LungeForward(Mathf.Max(0f, b - 1e-4f));
                float after = CreatureAttackMath.LungeForward(Mathf.Min(1f, b + 1e-4f));
                Assert.That(Mathf.Abs(after - before), Is.LessThan(1e-3f),
                    $"phase={b} 경계 연속성 — 좌우 1e-4 차이 < 1e-3");
            }
        }

        [Test]
        public void LungeForward_TrajectoryExtremes_Pinned()
        {
            // 궤적 최대 ≈ +0.45(돌진), 최소 ≈ -0.12(웅크림 후퇴) — 수식 단일 소스 진폭 고정
            float max = float.MinValue, min = float.MaxValue;
            for (int i = 0; i <= 2000; i++)
            {
                float v = CreatureAttackMath.LungeForward(i / 2000f);
                max = Mathf.Max(max, v);
                min = Mathf.Min(min, v);
            }
            Assert.That(max, Is.EqualTo(0.45f).Within(1e-3f), "러지 최대 전방 오프셋 ≈ +0.45m");
            Assert.That(min, Is.EqualTo(-0.12f).Within(1e-3f), "러지 최소(웅크림 당김) ≈ -0.12m");
        }

        [Test]
        public void IsStrikeMoment_TrueOnlyWithinStrikeWindow()
        {
            // 타격 모먼트 = [SwingEnd-0.06, SwingEnd) 한 구간에서만 true — 창 고정
            float windowStart = CreatureAttackMath.SwingEnd - 0.06f;
            Assert.That(CreatureAttackMath.IsStrikeMoment(windowStart), Is.True, "창 시작 경계(포함) — true");
            Assert.That(CreatureAttackMath.IsStrikeMoment((windowStart + CreatureAttackMath.SwingEnd) * 0.5f), Is.True, "창 중간 — true");
            Assert.That(CreatureAttackMath.IsStrikeMoment(CreatureAttackMath.SwingEnd - 1e-4f), Is.True, "창 끝 직전 — true");
            Assert.That(CreatureAttackMath.IsStrikeMoment(CreatureAttackMath.SwingEnd), Is.False, "창 끝(배제) — false");
            Assert.That(CreatureAttackMath.IsStrikeMoment(CreatureAttackMath.SwingEnd + 0.05f), Is.False, "Recovery — false");
            Assert.That(CreatureAttackMath.IsStrikeMoment(0.5f), Is.False, "Swing 전반부 — false");
            Assert.That(CreatureAttackMath.IsStrikeMoment(0f), Is.False, "Charge — false");
        }

        [Test]
        public void ClamOpenAmount_CycleBoundary_IsContinuous()
        {
            // 순환 연속: phase 0과 1에서 동일 개방량(닫힘 0) — 주기 경계 계약
            float atZero = CreatureLocomotionMath.ClamOpenAmount(0f, 1f);
            float atOne = CreatureLocomotionMath.ClamOpenAmount(1f, 1f);
            Assert.That(atZero, Is.EqualTo(0f).Within(1e-5f), "phase 0 — 닫힘");
            Assert.That(atOne, Is.EqualTo(0f).Within(1e-5f), "phase 1 — 닫힘(순환 연속)");

            // 개방 유지 상수부 양끝도 연속 — t=0.2 직전/직후 개방량 근접
            float beforeHold = CreatureLocomotionMath.ClamOpenAmount(0.2f - 1e-4f, 1f);
            float atHold = CreatureLocomotionMath.ClamOpenAmount(0.2f, 1f);
            Assert.That(beforeHold, Is.EqualTo(1f).Within(1e-3f), "개방 완료 직전 — 열림");
            Assert.That(atHold, Is.EqualTo(1f).Within(1e-5f), "유지 구간 진입 — 열림");
        }

        // ══════════════════ ④ 컴포넌트 public 계약(리플렉션 금지) ══════════════════

        private const string AnimatorSrc = "Assets/Scripts/Systems/Animation/Procedural/SpecialCreatureAnimator.cs";
        private static string ReadAnimator() => System.IO.File.ReadAllText(AnimatorSrc);

        [Test]
        public void ComponentContract_AddComponent_ApplyCreatureModule_NoException()
        {
            // RequireComponent로 Animator/ProceduralBoneMap 자동 부착 — EditMode GameObject 생성 허용(지시서 계약)
            var go = new GameObject("TestSpecialCreature");
            try
            {
                SpecialCreatureAnimator anim = go.AddComponent<SpecialCreatureAnimator>();
                Assert.That(anim, Is.Not.Null, "컴포넌트 부착 성공");
                Assert.DoesNotThrow(() => anim.ApplyCreatureModule("poison_snake"),
                    "모듈 라우팅 public API — 무예외 계약");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ComponentContract_TriggerLunge_NoException()
        {
            var go = new GameObject("TestSpecialCreatureLunge");
            try
            {
                SpecialCreatureAnimator anim = go.AddComponent<SpecialCreatureAnimator>();
                Assert.DoesNotThrow(() => anim.TriggerLunge(), "러지 발동 public API — 무예외 계약");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TriggerLunge_CooldownContract_SourcePinned()
        {
            // EditMode에서 러지 활성 플래그(private)는 관찰 불가 — 대신 쿨다운 상수 계약을
            // 소스 핀(컴파일 계약)으로 고정: 쿨다운 = TotalDuration + 0.4f, 발동 가드 2중 조건.
            // (CreatureAttackMath.TotalDuration == 0.8f는 AttackDuration_Constants_Pinned에서 고정 → 쿨다운 = 1.2s)
            string s = ReadAnimator();
            Assert.That(s, Does.Contain("public static readonly float LungeCooldown = CreatureAttackMath.TotalDuration + 0.4f;"),
                "쿨다운 상수 = 러지 총 진행시간 + 휴식 0.4s(= 1.2s) 유도식 핀");
            Assert.That(s, Does.Contain("if (_lungeTimer < 0f && Time.time - _lastLungeTime > LungeCooldown)"),
                "발동 가드: 러지 비활성 + 쿨다운 경과 2중 조건 — 쿨다운 내 2연속 호출은 상태 변경 없음");
            Assert.That(s, Does.Contain("public bool TriggerLunge()"),
                "TriggerLunge public API 계약(CreatureAttackModules.cs 헤더 지정 이름) — [6.13 후속] bool 반환 계약");
        }

        [Test]
        public void Update_DispatchOrder_SourcePinned()
        {
            // Update 흐름 계약: 모듈 경로 우선 디스패치(기존 스위치 건너뜀) + 러지 오버레이는 모션 적용 후.
            string s = ReadAnimator();
            Assert.That(s, Does.Contain("if (_locoModule != CreatureLocoModule.None)"),
                "None이 아니면 모듈 경로 디스패치(기존 49차 스위치 앞 분기)");
            Assert.That(s, Does.Contain("UpdateLunge();"),
                "러지 오버레이 — 모듈/기존 모션 적용 후 호출");
        }

        [Test]
        public void TriggerLunge_CooldownBoolContract_FirstTrueThenFalse()
        {
            // [6.13 후속] bool 반환 계약 갱신: 첫 호출 true(발동 성공) / 직후 재호출 false(러지 활성 중 — 연타 차단).
            var go = new GameObject("TestLungeBool");
            try
            {
                SpecialCreatureAnimator anim = go.AddComponent<SpecialCreatureAnimator>();
                Assert.That(anim.TriggerLunge(), Is.True, "첫 발동 — 성공 true");
                Assert.That(anim.TriggerLunge(), Is.False, "러지 활성 중 재발동 — false");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void LungeStrike_FiresExactlyOncePerLunge_AtStrikeWindowEntry()
        {
            // [6.13 후속] AdvanceLunge 주입 진행으로 LungeStrike 계약 검증 — 리플렉션 금지, Play 의존 금지.
            // 타격 창 = phase01 ∈ [SwingEnd-0.06, SwingEnd) = 시간 [0.502, 0.55)s — 0.1s 스텝으로는
            // 창을 건너뛰므로(0.5→0.6 샘플) 창을 복수 샘플로 통과시키는 0.01s 스텝을 사용한다
            // (가드 없으면 다발 발화 → '러지당 정확히 1회' 검증 강도 확보).
            var go = new GameObject("TestLungeStrike");
            try
            {
                SpecialCreatureAnimator anim = go.AddComponent<SpecialCreatureAnimator>();
                int fired = 0;
                anim.LungeStrike += () => fired++;

                // ── 러지 1회차 ──
                Assert.That(anim.TriggerLunge(), Is.True, "러지 1회차 발동");

                // Charge 구간(0~0.25s) — 타격 창 진입 전: 이벤트 0회 확인(미발화 구간 계약).
                for (int i = 0; i < 5; i++) anim.AdvanceLunge(0.05f);   // 총 0.25s = ChargeEnd
                Assert.That(fired, Is.EqualTo(0), "Charge 구간 — LungeStrike 미발화");

                // Swing(타격 창 포함)+Recovery — 0.01s 스텝으로 창 [0.502, 0.55)s를 복수 샘플로 통과,
                // 총 0.25 + 0.60 = 0.85s > 0.8s(TotalDuration) 완주.
                for (int i = 0; i < 60; i++) anim.AdvanceLunge(0.01f);
                Assert.That(fired, Is.EqualTo(1), "타격 창 통과 — 러지 1회당 정확히 1회 발화");

                // 완주 후 잔여 진행 + 쿨다운 내 재발동 시도 — 추가 발화 없음.
                for (int i = 0; i < 2; i++) anim.AdvanceLunge(0.1f);
                Assert.That(anim.TriggerLunge(), Is.False, "완주 직후 재발동 — 쿨다운 내 false");
                Assert.That(fired, Is.EqualTo(1), "완주 후 — 무발화 유지");

                // ── 러지 2회차(러지당 1회 계약 — 시작 시 가드 리셋 검증) ──
                // EditMode는 Time.time이 진행하지 않아 쿨다운 경과 대기가 불가 → ForTest 시임으로 리셋
                // (리플렉션 금지 계약 대안). 창 통과 진행은 1회차와 동일.
                anim.ResetLungeCooldownForTest();
                Assert.That(anim.TriggerLunge(), Is.True, "쿨다운 리셋 후 재발동 — true");
                for (int i = 0; i < 5; i++) anim.AdvanceLunge(0.05f);
                Assert.That(fired, Is.EqualTo(1), "러지 2회차 Charge 구간 — 여전히 1회");
                for (int i = 0; i < 60; i++) anim.AdvanceLunge(0.01f);
                Assert.That(fired, Is.EqualTo(2), "러지 2회차 — 다시 정확히 1회(러지당 1회 계약)");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void LungeStrikeHook_SourcePinned()
        {
            // [6.13 후속] 히트 훅 + 테스트 시임 시그니처 컴파일 계약 핀(기존 SourcePinned 스타일 준용).
            string s = ReadAnimator();
            Assert.That(s, Does.Contain("public event System.Action LungeStrike;"), "히트 훅 이벤트 계약");
            Assert.That(s, Does.Contain("if (CreatureAttackMath.IsStrikeMoment(phase01) && !_strikeFired)"),
                "창 진입 상승 에지 + 1회 발화 가드 조건");
            Assert.That(s, Does.Contain("_strikeFired = true;"), "가드 선행 — 이벤트 1회 보장");
            Assert.That(s, Does.Contain("LungeStrike?.Invoke();"), "이벤트 발화");
            Assert.That(s, Does.Contain("_strikeFired = false;"), "러지 시작 시 가드 리셋(러지당 1회)");
            Assert.That(s, Does.Contain("internal void AdvanceLunge(float deltaTime)"),
                "테스트 시임 — deltaTime 주입(Time 의존 제거)");
            Assert.That(s, Does.Contain("AdvanceLunge(Time.deltaTime);"), "UpdateLunge는 시임 위임만");
        }
    }
}
