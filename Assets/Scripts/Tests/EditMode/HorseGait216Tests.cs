using NUnit.Framework;
using ProjectName.Systems;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [216차 P-R2] 절차적 보행 애니 계약 — HorseGaitSynth 순수 함수(StrideHz/SwingDeg) 앵커 검증 +
    /// 본명/축환산/마커 소스핀. [217차 P2] 실애니 전환 — 속도 알림 1행·SpawnHorse 절차 부착 소스핀은
    /// 부정 전환(철수 검증), 순수 함수 테스트 3건은 무손상 유지.
    /// - StrideHz/SwingDeg/FoldBobEnvelope는 internal static — InternalsVisibleTo(ProjectName.Tests.EditMode)
    ///   경유 직접판정([103차 F-1] 선례).
    /// - 컴파일/Play 판정은 본 테스트 범위 외(편집만 계약).
    /// </summary>
    public class HorseGait216Tests
    {
        static string Read(string p) => System.IO.File.ReadAllText(p);

        // ── ① StrideHz — 정지 0 + 걷기/질주 앵커(역레르프+클램프 선형보간) ──

        [Test]
        public void StrideHz_StopZero_And_GaitAnchors()
        {
            Assert.That(HorseGaitSynth.StrideHz(0f), Is.EqualTo(0f),
                "[216차 P-R2] 정지(0) → 주파수 0 — 위상 동결(정지 수렴 계약 전제)");
            Assert.That(HorseGaitSynth.StrideHz(HorseGaitSynth.StopSpeedEps), Is.EqualTo(0f),
                "[216차 P-R2] 정지 임계(≤0.01) → 0 게이트");
            Assert.That(HorseGaitSynth.StrideHz(2.2f), Is.EqualTo(1.6f).Within(0.1f),
                "[216차 P-R2] walk(2.2) 앵커 → 1.6Hz");
            Assert.That(HorseGaitSynth.StrideHz(7.5f), Is.EqualTo(2.6f).Within(0.1f),
                "[216차 P-R2] gallop(7.5) 앵커 → 2.6Hz");
            Assert.That(HorseGaitSynth.StrideHz(2.2f), Is.LessThan(HorseGaitSynth.StrideHz(7.5f)),
                "[216차 P-R2] 걷기 < 질주 — 주파수 단조");
        }

        // ── ② SwingDeg — 정지 0 + 진폭 앵커/단조 ──

        [Test]
        public void SwingDeg_StopZero_And_Monotonic()
        {
            Assert.That(HorseGaitSynth.SwingDeg(0f), Is.EqualTo(0f),
                "[216차 P-R2] 정지(0) → 스윙 진폭 0 — 바인드 복귀(214차 정립 유지)");
            Assert.That(HorseGaitSynth.SwingDeg(2.2f), Is.GreaterThan(20f),
                "[216차 P-R2] walk 스윙 진폭 26° 앵커 부근(>20)");
            Assert.That(HorseGaitSynth.SwingDeg(7.5f), Is.GreaterThan(HorseGaitSynth.SwingDeg(2.2f)),
                "[216차 P-R2] 질주(38°) > 걷기(26°) — 진폭 속도 비례 단조");
        }

        // ── ② 보조 — 접힘/바디밥 진폭 배율도 정지 수렴(요구 7: speed≈0 → fold/bob 0) ──

        [Test]
        public void FoldBobEnvelope_StopConvergence_AndShape()
        {
            Assert.That(HorseGaitSynth.FoldBobEnvelope(0f), Is.EqualTo(0f).Within(0.0001f),
                "[216차 P-R2] 정지 → 접힘/바디밥 배율 0 — 바인드 복귀 보장");
            Assert.That(HorseGaitSynth.FoldBobEnvelope(7.5f), Is.EqualTo(1f).Within(0.0001f),
                "[216차 P-R2] 질주 → 배율 1.0(걷기 0.5→질주 1.0 셰이프 — 과접힘 방지)");
        }

        // ── ③ 소스핀(217차 부정 전환) — MountLocomotion 속도 알림 철수 ──

        [Test]
        public void MountLocomotion_NotifySpeed_Removed()
        {
            string src = Read("Assets/Scripts/Systems/MountLocomotion.cs");
            Assert.That(src, Does.Not.Contain("NotifySpeed(speed)"),
                "[217차 P2] Tick 말미 속도 알림 1행 철수 — 부착되지 않는 컴포넌트 대상이라 불요.");
            Assert.That(src, Does.Not.Contain("GetComponent<HorseGaitSynth>()"),
                "[217차 P2] 알림 수신처 참조 소멸 — 철수 행과 동반 정리.");
            Assert.That(src, Does.Not.Contain("[216차 P-R2]"),
                "[217차 P2] 구배선 마커 주석 소멸 — 철수 행과 함께 제거.");
            Assert.That(src, Does.Contain("SetFloat(\"Speed\", speed)"),
                "[216차 P-R2] 컨트롤러 Speed 파라미터 구동 유지 — Walk/Gallop 전이 임계(0.1/3.0) 계약.");
        }

        // ── ③ 소스핀(217차 부정 전환) — SpawnHorse 절차 보행 부착 철수 ──

        [Test]
        public void HorseMountSystem_SpawnHorse_GaitSynth_Removed()
        {
            string src = Read("Assets/Scripts/Systems/HorseMountSystem.cs");
            Assert.That(src, Does.Not.Contain("AddComponent<HorseGaitSynth>()"),
                "[217차 P2] SpawnHorse 절차 보행 부착 철수 — 실애니와 동일 본 경합 방지.");
            Assert.That(src, Does.Not.Contain("gait.CaptureBindPose()"),
                "[217차 P2] 부착 동반 바인드 캡처 소멸 — 부착 블록 삭제와 함께 제거.");
            Assert.That(src, Does.Not.Contain("[216차 P-R2]"),
                "[217차 P2] 구배선 마커 주석 소멸 — 철수 행과 함께 제거.");
            Assert.That(src, Does.Contain("runtimeAnimatorController"),
                "[217차 P2] SpawnHorse 애니메이터 복원 — 컨트롤러 할당으로 실애니 구동.");
        }

        // ── ③ 소스핀 — HorseGaitSynth 본명/축환산/마커 ──

        [Test]
        public void HorseGaitSynth_SourcePins_BonesAxisMarker()
        {
            string src = Read("Assets/Scripts/Systems/HorseGaitSynth.cs");
            Assert.That(src, Does.Contain("upper_arm.L"),
                "[216차 P-R2] 전측 상완 본명 실측 핀(W0b 프로브 — 3품종 공통 38본)");
            Assert.That(src, Does.Contain("thigh.L"),
                "[216차 P-R2] 후측 대퇴 본명 실측 핀(legB 대각 쌍 구성원)");
            Assert.That(src, Does.Contain("InverseTransformDirection"),
                "[216차 P-R2] 월드 말 오른쪽 → 부모 로컬 축 환산(매 프레임 재계산)");
            Assert.That(src, Does.Contain("[216차 P-R2]"),
                "[216차 P-R2] 클래스/함수 마커 주석");
        }
    }
}
