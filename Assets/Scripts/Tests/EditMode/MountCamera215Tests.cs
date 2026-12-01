using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [215차 P-M1] 말 탑승 카메라/이동 수리 계약 — Mount/Dismount의 PlayerMovement disable 제거 +
    /// PlayerMovement 이동/중력 갱신 경로 IsMounted 게이트 + MountLocomotion 접지 진단 1행 배선 핀.
    /// 소스 핀 계약(계획 docs/215_MOUNT_CAMERA_SPEAR_CADENCE_PLAN.md §P-M1 — 컴파일/Play 판정은 본 테스트 범위 외).
    /// </summary>
    public class MountCamera215Tests
    {
        static string Read(string p) => System.IO.File.ReadAllText(p);

        [Test]
        public void MountDismount_PlayerMovementDisable_Removed()
        {
            string src = Read("Assets/Scripts/Systems/HorseMountSystem.cs");
            Assert.That(src, Does.Not.Contain("_playerMover.enabled = false"),
                "[215차 P-M1] Mount()의 PlayerMovement 전체 disable 제거 — 카메라 팔로우(LateUpdate) 동결 근원");
            Assert.That(src, Does.Not.Contain("_playerMover.enabled = true"),
                "[215차 P-M1] Dismount() 재활성 제거(멱등) — disable 제거와 짝");
        }

        [Test]
        public void PlayerMovement_MountedMovementGate_Wired()
        {
            string src = Read("Assets/Scripts/Systems/PlayerMovement.cs");
            Assert.That(src, Does.Contain("[215차 P-M1]"),
                "[215차 P-M1] 이동/중력 갱신 경로 게이트 마커(WASD 이동+수직속도/중력 스킵)");
            Assert.That(src, Does.Contain("HorseMountSystem.IsMounted"),
                "[215차 P-M1] IsMounted 게이트 참조 — 기존 3게이트(E침대·구르기·점프)와 동일 소스");
        }

        [Test]
        public void MountLocomotion_GroundDiag_AndResetHook_Wired()
        {
            string mountSrc = Read("Assets/Scripts/Systems/HorseMountSystem.cs");
            Assert.That(mountSrc, Does.Contain("MountLocomotion.ResetGroundDiag()"),
                "[215차 P-M1] Mount() → 접지 진단 리셋 호출 배선");

            string locoSrc = Read("Assets/Scripts/Systems/MountLocomotion.cs");
            Assert.That(locoSrc, Does.Contain("[MountGround][215차]"),
                "[215차 P-M1] 접지 진단 로그 마커(수식 GetHeightAt vs 레이캐스트 비교 1행)");
            Assert.That(locoSrc, Does.Contain("ResetGroundDiag"),
                "[215차 P-M1] 리셋 훅 수신 — Mount() 호출과 짝");
        }

        [Test]
        public void MountRider_PlayerScale_Compensated_And_Restored()
        {
            string src = Read("Assets/Scripts/Systems/HorseMountSystem.cs");
            Assert.That(src, Does.Contain("216차 P-R1"),
                "[216차 P-R1] 탑승 플레이어 스케일 보정 마커 — 말 루트 균일 스케일(×2.11) 상속 거대화 수리");
            Assert.That(src, Does.Contain("localScale.x"),
                "[216차 P-R1] 말 루트 localScale.x 판독 — 씬 루트 스폰(localScale≡월드 스케일) 균일 스케일 역수 산출 근거(206차 소스핀 정합)");
            Assert.That(src, Does.Contain("1f / horseScale"),
                "[216차 P-R1] 말 스케일 역수 보정 — 플레이어 렌더/캡슐 1× 복귀(localPosition 무영향)");
            Assert.That(System.Text.RegularExpressions.Regex.Matches(src, "_preMountPlayerScale").Count,
                Is.GreaterThanOrEqualTo(2),
                "[216차 P-R1] _preMountPlayerScale 핀 2회 이상 — Mount() 프리마운트 캡처 + Dismount() 복원 짝");
        }
    }
}
