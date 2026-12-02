using NUnit.Framework;
using ProjectName.Systems;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [214차 P3] 검 그립 판정 미러-불변 계약 — WeaponEquipManager.SolveSwordTipAndGrip 추출 헬퍼.
    /// 근원(사용자 리포트): wood_sword 손잡이 반대 — 구 가드=최대 단면 앵커는 칼날부 단면(0.57~0.70)이
    /// argmax인 wood_sword에서 tipEnd를 손잡이 쪽 끝으로 선언 → 그립이 칼날 끝단에 스냅.
    /// 수리: 1차 판정 = 끝 상대 비교(미러 불변 — glTFast 런타임 X축 미러에서도 동일 물리 끝 지칭;
    /// 창 headMinus/headPlus 계열) — 끝 5슬라이스 최대 단면이 1.5배 이상 큰 쪽 = 칼날.
    /// 그립 앵커 = 손잡이(칼끝 반대쪽) 끝에서 안쪽으로 걸어 칼날 최대 단면 60% 미만의 좁은 런 무게중심.
    /// 판별이 근소(1.5배 미만)하면 폴백 — [237차]에서 폴백도 끝 상대 비교(미러 불변)로 교체되어
    /// 근소 차 케이스도 같은 철학의 연속판으로 판정한다(구 스팬 규칙 폐기).
    /// </summary>
    public class WeaponGripMirrorInvariant214Tests
    {
        private const int Slices = 20;

        private static System.Func<int, float> Indexer(float[] arr) => i => arr[i];

        // wood_sword 형태 단면 프로필 — 칼날 s0~8(0.57~0.70, 정점 s3=0.70), 전이 s9~13,
        // 가드 범프 s14~15(봉우리 0.50 — +쪽 끝 5슬라이스 창(s15~19)에는 하강엔드 0.42만 걸림),
        // 손잡이 s16~19(0.22~0.28). 실측: 칼날 argmax T≈0.175, 진가드 범프 T≈0.72~0.78.
        private static float[] WoodSwordProfile() => new float[]
        {
            0.57f, 0.60f, 0.64f, 0.70f, 0.68f, 0.65f, 0.62f, 0.58f, 0.57f,   // 칼날 s0~8
            0.52f, 0.48f, 0.45f, 0.43f, 0.42f,                               // 전이 s9~13
            0.50f, 0.42f,                                                    // 가드 범프 s14~15
            0.28f, 0.26f, 0.24f, 0.22f,                                      // 손잡이 s16~19
        };

        [Test]
        public void WoodSwordShape_BladeAtMinusEnd_TipMinus_GripNearHandleEnd()
        {
            WeaponEquipManager.SolveSwordTipAndGrip(Indexer(WoodSwordProfile()), Slices, out int tipEnd, out float gripT);
            Assert.AreEqual(-1, tipEnd,
                "[214차] 칼날 = 끝 5슬라이스 최대 단면이 큰 쪽 — wood_sword 칼끝은 −쪽(구 가드-앵커 판정의 반대).");
            Assert.That(gripT, Is.InRange(0.80f, 0.95f),
                "[214차] 그립 = 손잡이 런(s16~19) 무게중심 ≈0.90 — 구 결함(칼날 끝단 스냅) 재발 금지.");
        }

        [Test]
        public void MirroredWoodSword_TipPlus_GripMirrored_PhysicallySameHandle()
        {
            float[] src = WoodSwordProfile();
            var mirrored = new float[Slices];
            for (int i = 0; i < Slices; i++) mirrored[i] = src[Slices - 1 - i];

            WeaponEquipManager.SolveSwordTipAndGrip(Indexer(mirrored), Slices, out int tipEnd, out float gripT);
            WeaponEquipManager.SolveSwordTipAndGrip(Indexer(src), Slices, out int tipEnd0, out float gripT0);

            Assert.AreEqual(+1, tipEnd, "[214차] 미러 형태 — 칼날이 +쪽 끝으로 판정(원판정의 정확한 거울).");
            Assert.That(gripT, Is.InRange(0.05f, 0.20f), "[214차] 미러 그립 = 손잡이 런 무게중심 ≈0.10.");
            Assert.That(gripT0 + gripT, Is.EqualTo(1f).Within(0.01f),
                "[214차] 미러 불변 — 좌우 반전 배열의 그립 합 ≈1: glTFast 런타임 X축 미러에서도 동일 물리 손잡이 지칭.");
            Assert.AreEqual(-tipEnd0, tipEnd, "미러 판정은 원 판정의 부호 반전이어야 한다.");
        }

        [Test]
        public void NearEqualEnds_StoneSwordShape_FallsBackTo176Rule()
        {
            // stone_sword 형태(GLB 정점 실측): 끝 단면 −쪽 0.100 vs +쪽 0.090(근소 차), 가드=최대 단면 0.50 @ T0.425(중앙 근처)
            var arr = new float[]
            {
                0.10f, 0.10f, 0.10f, 0.10f, 0.10f, 0.10f, 0.10f, 0.10f,   // 샤프트 s0~7(−쪽 끝 0.100)
                0.50f,                                                    // 가드 s8(T0.425)
                0.10f, 0.10f, 0.10f, 0.10f, 0.10f, 0.10f,                 // 샤프트 s9~14
                0.09f, 0.09f, 0.09f, 0.09f, 0.09f,                        // 샤프트 s15~19(+쪽 끝 0.090)
            };
            WeaponEquipManager.SolveSwordTipAndGrip(Indexer(arr), Slices, out int tipEnd, out float gripT);

            // 폴백 분기 진입 조건 단언 — 끝 5슬라이스 최대 단면 비가 1.5배 미만(근소 차)
            float endMinus = 0f, endPlus = 0f;
            for (int s = 0; s < 5; s++) endMinus = System.Math.Max(endMinus, arr[s]);
            for (int s = Slices - 5; s < Slices; s++) endPlus = System.Math.Max(endPlus, arr[s]);
            float wideEnd = System.Math.Max(endMinus, endPlus);
            float narrowEnd = System.Math.Min(endMinus, endPlus);
            Assert.That(wideEnd, Is.LessThan(narrowEnd * 1.5f),
                "전제 — stone_sword 끝 단면 비 0.100/0.090 ≈1.11 < 1.5 → 1차 판정 미트리거(폴백 진입).");

            // 폴백 경로 진입 증명 = [237차] 폴백 공식값과의 동일성(1차 판정 그립 앵커값 0.80과 구별됨).
            // [237차] 폴백 미러불변화 — 판정이 스팬 기반에서 끝 상대 비교로 교체: 끝 5슬라이스 최대 단면이
            // 넓은 쪽 = 칼끝. stone_sword 형태(−쪽 0.100 vs +쪽 0.090)는 −쪽이 넓어 tipEnd=−1로 반전되며,
            // 그립 앵커 산식(가드→손잡이 끝 45%)은 계약 유지라 tipEnd 거울쌍과 gripT=1−값 쌍으로 재계산된다.
            int guardSlice = 0; float best = -1f;
            for (int s = 0; s < Slices; s++) { if (arr[s] > best) { best = arr[s]; guardSlice = s; } }
            float guardT = (guardSlice + 0.5f) / Slices;
            float expectedGrip = guardT + 0.45f * (1f - guardT);   // tipEnd=−1 → (1−guardT) 분기 — [237차] 폴백 공식
            Assert.AreEqual(-1, tipEnd,
                "[237차] 폴백 미러불변화 — 끝 5슬라이스 최대 단면이 넓은 쪽(−쪽 0.100) = 칼끝(구 스팬 판정 +1 폐기).");
            Assert.That(gripT, Is.EqualTo(expectedGrip).Within(0.0001f),
                "[237차] 폴백 gripT = 가드→손잡이 끝 45% 공식값(tipEnd 거울쌍 분기) — 폴백 경로 진입 핀.");
        }

        [Test]
        public void MirroredStoneSword_FallbackStaysMirrorInvariant_237()
        {
            // [237차] 폴백 미러 불변 보강 — 근소 차 프로필의 원본/X미러 입력이 동일 물리 끝·그립점을 지칭.
            var arr = new float[]
            {
                0.10f, 0.10f, 0.10f, 0.10f, 0.10f, 0.10f, 0.10f, 0.10f,   // 샤프트 s0~7(−쪽 끝 0.100)
                0.50f,                                                    // 가드 s8(T0.425)
                0.10f, 0.10f, 0.10f, 0.10f, 0.10f, 0.10f,                 // 샤프트 s9~14
                0.09f, 0.09f, 0.09f, 0.09f, 0.09f,                        // 샤프트 s15~19(+쪽 끝 0.090)
            };
            var mirrored = new float[Slices];
            for (int i = 0; i < Slices; i++) mirrored[i] = arr[Slices - 1 - i];

            WeaponEquipManager.SolveSwordTipAndGrip(Indexer(arr), Slices, out int tipEnd0, out float gripT0);
            WeaponEquipManager.SolveSwordTipAndGrip(Indexer(mirrored), Slices, out int tipEndM, out float gripTM);

            Assert.AreEqual(-tipEnd0, tipEndM,
                "[237차] 폴백 미러 불변 — X미러 입력도 동일 물리 끝 지칭(부호 반전 쌍).");
            Assert.That(gripT0 + gripTM, Is.EqualTo(1f).Within(0.01f),
                "[237차] 폴백 그립 거울 쌍 — 합 1: 근소 차 케이스도 동일 물리 그립점.");
        }

        [Test]
        public void UniformBar_FallsBackWithoutThrow()
        {
            var arr = new float[Slices];
            for (int i = 0; i < Slices; i++) arr[i] = 0.3f;
            WeaponEquipManager.SolveSwordTipAndGrip(Indexer(arr), Slices, out int tipEnd, out float gripT);

            // 균일 봉: 끝 단면 비 1.0 < 1.5 → 폴백 진입. 예외 없이 반환 자체가 no-throw 증명.
            // tipEnd 타이브레이크 의존(갱신 대상): 전 단면 동률 — 구현 argmax strict(>) 첫 슬라이스(s0) 유지가 전제.
            // 구현 타이브레이크가 변경되면 아래 guardSlice 재계산과 tipEnd 기대(+1)를 함께 갱신할 것.
            int guardSlice = 0; float best = -1f;
            for (int s = 0; s < Slices; s++) { if (arr[s] > best) { best = arr[s]; guardSlice = s; } }
            float guardT = (guardSlice + 0.5f) / Slices;
            float expectedGrip = guardT + 0.45f * (0f - guardT);   // tipEnd=+1 → (0−guardT) 분기 — 구현과 동일 분기([176차] 폴백)
            Assert.AreEqual(+1, tipEnd,
                "균일 봉 — 테이퍼 없음(endPlus3 <= endMinus3 동률 → +1)·가드 스팬 판정 +1(폴백 결정론).");
            Assert.That(gripT, Is.EqualTo(expectedGrip).Within(0.0001f),
                "폴백 경로 진입 — [176차] 공식값 그대로 반환(1차 판정 미발동, 예외 없음).");
        }
    }
}
