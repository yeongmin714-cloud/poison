// [6.13 확장 — 기타 6종 절차 공격 모듈] 기존 AttackPhaseJob(ActionModules.cs)은 상체 IK 기반이라
// 손/팔이 없는 4족·무수족(거미/뱀/슬라임/조개/박쥐/까마귀)에 부적합하다. 본 모듈은 전신 러지
// (Lunge: 웅크림 → 전방 돌진 + 머리/턱 스냅 → 복귀) 패턴으로 무수족 전투동을 표현한다.
//
// 기간 계약: ProceduralAnimStateMachine의 Attack 상태 지속시간(0.8s, Update L121)과 동일 —
// StateTime을 그대로 phase01 = StateTime / TotalDuration으로 정규화해 연동한다.
// SpecialCreatureAnimator.TriggerLunge()가 이 모듈의 런타임 구동부(쿨다운·복원 포함).
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace ProjectName.Systems.Animation.Procedural.Actions
{
    /// <summary>
    /// 무수족 전신 러지 공격 위상 함수 단일 소스 — 순수 함수(상태 없음).
    /// phase01은 0..1(전체 0.8s 정규화). 창 상수: Charge [0,0.25) / Swing [0.25,0.6875) / Recovery [0.6875,1].
    /// 모든 경계에서 연속(0 → -0.12 → +0.45 → 0 러지 궤적) — 경계값 테스트가 이 상수를 고정한다.
    /// </summary>
    public static class CreatureAttackMath
    {
        /// <summary>전체 공격 지속시간(초) — ProceduralAnimStateMachine Attack 상태 계약과 동일.</summary>
        public const float TotalDuration = 0.8f;
        /// <summary>Charge 구간 끝(phase01) — 0.2s.</summary>
        public const float ChargeEnd = 0.25f;
        /// <summary>Swing 구간 끝(phase01) — 0.55s(스윙 0.35s).</summary>
        public const float SwingEnd = 0.6875f;

        const float TwoPi = 6.28318530717958647692f;

        /// <summary>전방 러지 오프셋(m, 모델 전방 +). Charge에서 뒤로 -0.12 당김, Swing에서 +0.45 돌진, Recovery에서 복귀.</summary>
        [BurstCompile]
        public static float LungeForward(float phase01)
        {
            float p = math.clamp(phase01, 0f, 1f);
            if (p < ChargeEnd)
            {
                float q = p / ChargeEnd;
                return -0.12f * math.smoothstep(0f, 1f, q); // 위로 당김(웅크리며 후퇴)
            }
            if (p < SwingEnd)
            {
                float s = (p - ChargeEnd) / (SwingEnd - ChargeEnd);
                float easeOut = 1f - (1f - s) * (1f - s);   // 가속 돌진
                return -0.12f + 0.57f * easeOut;            // -0.12 → +0.45
            }
            float r = (p - SwingEnd) / (1f - SwingEnd);
            return 0.45f * (1f - math.smoothstep(0f, 1f, r)); // 감쇠 복귀
        }

        /// <summary>수직 웅크림 오프셋(m, 음수=아래). Charge에서 최대 -0.08, Swing에서 반영(-0.02), Recovery에서 0 복귀.</summary>
        [BurstCompile]
        public static float Crouch(float phase01)
        {
            float p = math.clamp(phase01, 0f, 1f);
            if (p < ChargeEnd)
            {
                float q = p / ChargeEnd;
                return -0.08f * q;
            }
            if (p < SwingEnd)
            {
                float s = (p - ChargeEnd) / (SwingEnd - ChargeEnd);
                return math.lerp(-0.08f, -0.02f, s);
            }
            float r = (p - SwingEnd) / (1f - SwingEnd);
            return -0.02f * (1f - math.smoothstep(0f, 1f, r));
        }

        /// <summary>
        /// 머리/턱 스냅 각도(도, + = 뒤로 젖힘/위, − = 앞으로 스냅/아래).
        /// Charge에서 +12°(위협 젖힘), Swing에서 −28°(턱 스냅 타격), Recovery에서 0 복귀.
        /// </summary>
        [BurstCompile]
        public static float HeadSnapDeg(float phase01)
        {
            float p = math.clamp(phase01, 0f, 1f);
            if (p < ChargeEnd)
            {
                float q = p / ChargeEnd;
                return 12f * math.smoothstep(0f, 1f, q);
            }
            if (p < SwingEnd)
            {
                float s = (p - ChargeEnd) / (SwingEnd - ChargeEnd);
                float easeOut = 1f - (1f - s) * (1f - s);
                return math.lerp(12f, -28f, easeOut);
            }
            float r = (p - SwingEnd) / (1f - SwingEnd);
            return -28f * (1f - math.smoothstep(0f, 1f, r));
        }

        /// <summary>러지가 타격점(전방 피크)에 도달했는가 — 히트 판정 훅용(피크 = SwingEnd 직전).</summary>
        [BurstCompile]
        public static bool IsStrikeMoment(float phase01)
        {
            return phase01 >= SwingEnd - 0.06f && phase01 < SwingEnd;
        }
    }

    /// <summary>
    /// 전신 러지 포즈 산출 잡 — 단일 개체(OutOffset/OutHeadDeg 1요소 배열 계약, AttackPhaseJob과 동일 패턴).
    /// 입력 phase01은 ProceduralAnimStateMachine StateTime / CreatureAttackMath.TotalDuration으로 정규화해 전달.
    /// </summary>
    [BurstCompile]
    public struct LungeAttackJob : IJob
    {
        [ReadOnly] public float Phase01; // 0..1 정규화 공격 진행도

        public NativeArray<float> OutLungeForward; // m (모델 전방 +)
        public NativeArray<float> OutCrouch;       // m (음수=웅크림)
        public NativeArray<float> OutHeadSnapDeg;  // 도 (+=젖힘, −=턱 스냅)
        public NativeArray<bool> OutStrike;        // 타격 모먼트 플래그

        public void Execute()
        {
            OutLungeForward[0] = CreatureAttackMath.LungeForward(Phase01);
            OutCrouch[0] = CreatureAttackMath.Crouch(Phase01);
            OutHeadSnapDeg[0] = CreatureAttackMath.HeadSnapDeg(Phase01);
            OutStrike[0] = CreatureAttackMath.IsStrikeMoment(Phase01);
        }
    }
}
