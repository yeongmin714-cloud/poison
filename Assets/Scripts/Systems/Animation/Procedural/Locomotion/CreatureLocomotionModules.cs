// [6.13 확장 — 기타 6종 절차 이동 모듈] VARCO 신규 모델(bone_N 제네릭 스켈레톤) 스폰 종 전용
// 절차 이동 모듈 — 기존 QuadrupedLocomotionModules.cs의 모듈 구조/인터페이스(Burst IJobParallelFor +
// NativeArray 입출력)를 동일하게 따른다. 클립 미보유 6종(spider/poison_snake/slime/clam/bat/crow 계열)은
// {이름}_AC 컨트롤러가 없으므로 이 모듈의 위상 함수가 보행/이동 모션의 단일 소스가 된다.
//
// 라우팅: CreatureLocomotionRouter.Resolve(monsterId) → SpecialCreatureAnimator.ApplyCreatureModule
// (MonsterSpawner.CreateMonster가 스폰 시 호출). None이면 기존 creatureType 동작 유지(기존 계약 무변경).
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace ProjectName.Systems.Animation.Procedural.Locomotion
{
    /// <summary>기타 6종 절차 이동 모듈 종류 — SpecialCreatureAnimator가 Update에서 디스패치한다.</summary>
    public enum CreatureLocoModule
    {
        None,    // 미라우팅 — 기존 CreatureType 스위치 동작 유지
        Crawl,   // 거미(Ice_Spider) — 6/8다리 교대 위상 보행
        Slither, // 뱀(Cute_Cobra/poison_snake) — 정현파 몸통 꿈틀
        Blob,    // 슬라임(Cute_Green_Slime) — 스케일 펄스 + 점프
        Flap,    // 박쥐/까마귀(Cute_Bat/Cute_Black_Crow) — 날갯짓 + 호버
        Clam,    // 조개(Monstrous_Deep_Clam) — 개폐(이동 거의 없음)
    }

    /// <summary>
    /// def.id → 이동 모듈 라우팅 단일 소스. MonsterSpawner(스폰)와 테스트가 함께 사용.
    /// 레거시/쇼케이스 id(spider/ice_spider, clam/deep_clam)도 MonsterSpawner 특수형 목록과 동일하게 수용.
    /// </summary>
    public static class CreatureLocomotionRouter
    {
        public static CreatureLocoModule Resolve(string monsterId)
        {
            switch (monsterId)
            {
                case "spider":
                case "ice_spider":
                    return CreatureLocoModule.Crawl;
                case "poison_snake":
                case "cobra":
                    return CreatureLocoModule.Slither;
                case "slime":
                    return CreatureLocoModule.Blob;
                case "bat":
                case "crow":
                    return CreatureLocoModule.Flap;
                case "clam":
                case "deep_clam":
                    return CreatureLocoModule.Clam;
                default:
                    return CreatureLocoModule.None;
            }
        }
    }

    /// <summary>
    /// 모듈 위상 함수 단일 소스 — 순수 함수(상태 없음, 프레임레이트 독립).
    /// [BurstCompile] 정적 직접 호출 계약: Burst 잡 내부에서 호출되면 Burst 컴파일, 관리 코드
    /// (SpecialCreatureAnimator/테스트)에서 호출되면 관리 IL로 실행 — 동일 수식이므로 결과 동일.
    /// phase는 '사이클' 단위(0..1 연속, freq는 cycles/sec) — 기존 49차 모션의
    /// Mathf.Sin(_phase * freq * 2π) 위상 규약과 동일 스케일.
    /// </summary>
    public static class CreatureLocomotionMath
    {
        const float TwoPi = 6.28318530717958647692f;

        /// <summary>
        /// 거미 다리 보행 위상(도) — 좌우 교대 + 같은쪽 다리 균등 간격(교대 사지보행).
        /// legCount 6 → 한쪽 3다리가 1/3 사이클 간격, 8 → 4다리가 1/4 간격.
        /// offsetCycles = (홀짝 좌우 × 0.5) + (같은쪽 내 순번 / 같은쪽 다리 수).
        /// legCount &lt;= 0이면 1로 클램프(0 divisio 방어 — NaN 금지 계약).
        /// </summary>
        [BurstCompile]
        public static float CrawlLegPhaseDeg(int legIndex, int legCount, float phase, float freq, float ampDeg)
        {
            int half = legCount / 2;
            if (half < 1) half = 1;
            float sideOffset = (legIndex % 2 == 0) ? 0f : 0.5f;
            float pairOffset = (float)(legIndex / 2) / (float)half;
            float offset = sideOffset + pairOffset;
            float s = math.sin((phase + offset) * freq * TwoPi);
            return ampDeg * s;
        }

        /// <summary>
        /// 뱀 정현파 몸통 꿈틀(도) — 진행 반대 방향으로 전파하는 이동파.
        /// segmentIndex 0(머리)→segmentCount-1(꼬리): 꼬리로 갈수록 진폭 증폭(0.5→1.0) +
        /// 세그먼트당 0.35 사이클 위상 지연(파동 전파). speed01(0~1)로 이동 진폭 스케일.
        /// segmentCount &lt;= 1이면 지연 0(단일 세그먼트 안전).
        /// </summary>
        [BurstCompile]
        public static float SlitherSwayDeg(int segmentIndex, int segmentCount, float phase, float freq, float ampDeg, float speed01)
        {
            float n = (segmentCount > 1)
                ? math.clamp((float)segmentIndex / (float)(segmentCount - 1), 0f, 1f)
                : 0f;
            float lag = n * 0.35f;
            float s = math.sin((phase - lag) * freq * TwoPi);
            float ampScale = (0.5f + 0.5f * n) * math.clamp(speed01, 0f, 1f);
            return ampDeg * s * ampScale;
        }

        /// <summary>
        /// 슬라임 스케일 펄스 — y 배율(1±amp). phase 0/0.5에서 1(중립), 0.25에서 최대 신장,
        /// 0.75에서 최대 수축. 부피 보존 XZ 배율은 BlobXZScaleY로 얻는다(1/√sy).
        /// </summary>
        [BurstCompile]
        public static float BlobScaleY(float phase, float freq, float amp)
        {
            return 1f + amp * math.sin(phase * freq * TwoPi);
        }

        /// <summary>슬라임 부피 보존 XZ 배율 — sy가 0 이하로 가지 않도록 하한 0.1 클램프 후 1/√sy.</summary>
        [BurstCompile]
        public static float BlobXZScaleY(float scaleY)
        {
            float sy = math.clamp(scaleY, 0.1f, 10f);
            return 1f / math.sqrt(sy);
        }

        /// <summary>
        /// 날갯짓 위상(도) — 하강 스트로크를 약간 빠르게 하는 비대칭 사인
        /// (shape = 0.85 + 0.15·cos → sin이 양일 때(하강) 계수가 커진다). phase 0/0.5에서 0도.
        /// </summary>
        [BurstCompile]
        public static float FlapWingDeg(float phase, float freq, float ampDeg)
        {
            float s = math.sin(phase * freq * TwoPi);
            float shape = 0.85f + 0.15f * math.cos(phase * freq * TwoPi);
            return ampDeg * s * shape;
        }

        /// <summary>호버 부유 오프셋(m) — phase 0에서 최하점, 0.25에서 최고점인 사인.</summary>
        [BurstCompile]
        public static float HoverBob(float phase, float freq, float amp)
        {
            return amp * math.sin(phase * freq * TwoPi);
        }

        /// <summary>
        /// 조개 개폐량(0=닫힘, 1=열림) — 비대칭 주기: 빠른 개방(사이클 20%),
        /// 유지(20%), 느린 폐쇄(60%). 경계: t=0→0, 0.2→1, 0.4→1, 1→0 (연속, 열림 먼저).
        /// </summary>
        [BurstCompile]
        public static float ClamOpenAmount(float phase, float cycleFreq)
        {
            float t = math.frac(phase * cycleFreq);
            if (t < 0.2f) return t / 0.2f;            // 빠른 개방
            if (t < 0.4f) return 1f;                  // 유지
            return math.clamp(1f - (t - 0.4f) / 0.6f, 0f, 1f); // 느린 폐쇄
        }
    }

    /// <summary>
    /// 거미 다리 보행 — 다리별 관절 각도(도) 일괄 산출. index = 다리 1개.
    /// LegCount는 배치 전체 공유(동일 종 일괄 처리 계약 — QuadrupedLocomotionModules의
    /// SpineSegmentCounts 종별 배열 확장은 필요 시 후속).
    /// </summary>
    [BurstCompile]
    public struct CrawlGaitJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float> Phases;       // 다리 소속 개체의 누적 위상(사이클)
        [ReadOnly] public NativeArray<float> Frequencies;  // 다리별 주파수(cycles/sec)
        [ReadOnly] public NativeArray<float> Amplitudes;   // 다리별 진폭(도)
        [ReadOnly] public NativeArray<int> LegIndices;     // 다리별 개체 내 다리 인덱스
        [ReadOnly] public int LegCount;                    // 개체 다리 총수(6 또는 8 — 경계값)

        [WriteOnly] public NativeArray<float> OutLegAngleDegs;

        public void Execute(int index)
        {
            OutLegAngleDegs[index] = CreatureLocomotionMath.CrawlLegPhaseDeg(
                LegIndices[index], LegCount, Phases[index], Frequencies[index], Amplitudes[index]);
        }
    }

    /// <summary>뱀 정현파 몸통 — 세그먼별 좌우 스웨이 각도(도) 일괄 산출. index = 세그먼트 1개.</summary>
    [BurstCompile]
    public struct SlitherWaveJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float> Phases;
        [ReadOnly] public NativeArray<float> Frequencies;
        [ReadOnly] public NativeArray<float> Amplitudes;
        [ReadOnly] public NativeArray<int> SegmentIndices; // 0=머리 … N-1=꼬리
        [ReadOnly] public NativeArray<float> Speed01s;     // 이동 정규 속도(0~1)

        [WriteOnly] public NativeArray<float> OutSwayDegs;

        public void Execute(int index)
        {
            OutSwayDegs[index] = CreatureLocomotionMath.SlitherSwayDeg(
                SegmentIndices[index], SegmentIndices.Length,
                Phases[index], Frequencies[index], Amplitudes[index], Speed01s[index]);
        }
    }

    /// <summary>슬라임 바운스 — 개체별 y/xz 스케일 배율 산출. index = 개체 1개.</summary>
    [BurstCompile]
    public struct BlobBounceJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float> Phases;
        [ReadOnly] public NativeArray<float> Frequencies;
        [ReadOnly] public NativeArray<float> Amplitudes;

        [WriteOnly] public NativeArray<float> OutScaleYs;
        [WriteOnly] public NativeArray<float> OutScaleXZs;

        public void Execute(int index)
        {
            float sy = CreatureLocomotionMath.BlobScaleY(Phases[index], Frequencies[index], Amplitudes[index]);
            OutScaleYs[index] = sy;
            OutScaleXZs[index] = CreatureLocomotionMath.BlobXZScaleY(sy);
        }
    }

    /// <summary>날갯짓 — 날개별 펄럭 각도(도) 산출. index = 날개 1개(좌/우).</summary>
    [BurstCompile]
    public struct FlapPhaseJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float> Phases;
        [ReadOnly] public NativeArray<float> Frequencies;
        [ReadOnly] public NativeArray<float> Amplitudes;

        [WriteOnly] public NativeArray<float> OutWingDegs;

        public void Execute(int index)
        {
            OutWingDegs[index] = CreatureLocomotionMath.FlapWingDeg(
                Phases[index], Frequencies[index], Amplitudes[index]);
        }
    }

    /// <summary>조개 개폐 — 개체별 개방량(0~1) 산출. index = 개체 1개.</summary>
    [BurstCompile]
    public struct ClamShellJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float> Phases;
        [ReadOnly] public NativeArray<float> CycleFreqs;

        [WriteOnly] public NativeArray<float> OutOpenAmounts;

        public void Execute(int index)
        {
            OutOpenAmounts[index] = CreatureLocomotionMath.ClamOpenAmount(
                Phases[index], CycleFreqs[index]);
        }
    }
}
