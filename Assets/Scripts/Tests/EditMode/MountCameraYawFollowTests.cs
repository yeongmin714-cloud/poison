using NUnit.Framework;

namespace ProjectName.Tests.EditMode
{
    /// <summary>
    /// [탑승 카메라 추종] 계약테스트 — 탑승 중 카메라 오빗 yaw가 말 조향 yaw에 직접 대입되는 소스핀.
    /// 근거: 탑승 중 커서 조향(MountLocomotion 무조건 경로)은 말 루트 회전을 Update에서 이미 Slerp로
    /// 스무딩한다. 과거 카메라 오빗 yaw는 별도 기록자에 추종 계수 보간을 한 번 더 얹어 이중 스무딩이 됐고,
    /// 시야가 말 뒤를 늦게 좇는 래그·러더로 탑승 중 시야 회전이 끊기는 언더부 원인이었다.
    /// 수리 = 추종 계수·기록자 보간을 fallback 강등 없이 근원 제거 + ApplyFollowCamera 내 탑승 게이트
    /// 한정 직접 대입 블록(조건: IsMounted + MountedHorseRoot 유효 + forward 수평 성분 존재).
    /// EditMode는 소스계약만 — 체감 판정은 Play 영역(컴파일/Play 실행은 본 테스트 범위 외).
    /// </summary>
    public class MountCameraYawFollowTests
    {
        private const string MovementSrcPath = "Assets/Scripts/Systems/PlayerMovement.cs";
        private const string MountSrcPath = "Assets/Scripts/Systems/HorseMountSystem.cs";
        private const string LocomotionSrcPath = "Assets/Scripts/Systems/MountLocomotion.cs";

        static string Read(string p) => System.IO.File.ReadAllText(p);

        // ── ① 직접 대입 블록 존재 — ApplyFollowCamera 내부, 오빗 소비점 이전 배치 ──

        [Test]
        public void YawFollow_Block_Wired_In_ApplyFollowCamera()
        {
            string src = Read(MovementSrcPath);
            int method = src.IndexOf("private void ApplyFollowCamera()", System.StringComparison.Ordinal);
            Assert.That(method, Is.GreaterThan(0), "ApplyFollowCamera 메서드 존재.");

            int orbit = src.IndexOf("Quaternion.Euler(_camPitch, _camYaw, 0f)", method, System.StringComparison.Ordinal);
            Assert.That(orbit, Is.GreaterThan(method), "오빗 yaw 소비점이 ApplyFollowCamera 내부 존재.");

            int assign = src.IndexOf("_camYaw = horseYaw;", method, System.StringComparison.Ordinal);
            Assert.That(assign, Is.GreaterThan(method),
                "말 조향 yaw 직접 대입이 ApplyFollowCamera 본문 내 배치 — 이동 대상 카메라 단일 기록자 계약 유지.");
            Assert.That(assign, Is.LessThan(orbit),
                "직접 대입 블록이 오빗 계산 이전 배치 — 이번 프레임 말 조향이 즉시 시야에 반영.");
        }

        // ── ② 직접 대입 계약 — 기록자 재스무딩 금지(이중 스무딩 근원 제거), 단일 스무딩 원은 MountLocomotion ──

        [Test]
        public void YawFollow_DirectAssignment_NoResmoothing()
        {
            string src = Read(MovementSrcPath);
            Assert.That(src, Does.Not.Contain("MountYawFollowSpeed"),
                "추종 계수 상수 잔존 금지 — fallback 보간 강등 없이 근원 제거(이중 스무딩 재도입 차단).");

            var c = typeof(ProjectName.Systems.PlayerMovement).GetField("MountYawFollowSpeed",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.That(c, Is.Null,
                "추종 계수 컴파일 결과 부재 — 소스 제거와 일치(재도입 시 본 테스트 갱신으로 승인 기록).");

            Assert.That(src, Does.Not.Contain("Mathf.LerpAngle(_camYaw"),
                "카메라 yaw 기록자 재보간 금지 — 기록자 추종 보간과 말 회전 스무딩의 겹침이 탑승 시야 래그·러더의 언더부 원인.");

            string locomotionSrc = Read(LocomotionSrcPath);
            Assert.That(locomotionSrc, Does.Contain("Quaternion.Slerp(horseRoot.rotation"),
                "단일 스무딩 원은 MountLocomotion의 말 루트 회전 Slerp — 카메라는 스무딩 없이 그 결과를 그대로 소비.");
        }

        // ── ③ 탑승 게이트 핀 2건 — 탑승 여부 게이트 + 탑승 말 루트 유효 게이트 ──

        [Test]
        public void MountGate_TwoPins_IsMounted_And_HorseRoot()
        {
            string src = Read(MovementSrcPath);
            int method = src.IndexOf("private void ApplyFollowCamera()", System.StringComparison.Ordinal);
            int orbit = src.IndexOf("Quaternion.Euler(_camPitch, _camYaw, 0f)", method, System.StringComparison.Ordinal);
            Assert.That(method, Is.GreaterThan(0), "ApplyFollowCamera 메서드 존재.");
            Assert.That(orbit, Is.GreaterThan(method), "오빗 yaw 소비점 존재.");

            // 게이트 ① 탑승 여부 — 직접 대입 블록 선두 게이트(비탑승 프레임 기록자 무영향).
            int gate = src.IndexOf("if (HorseMountSystem.IsMounted)", method, System.StringComparison.Ordinal);
            Assert.That(gate, Is.GreaterThan(method).And.LessThan(orbit),
                "게이트 ① 탑승 여부 — ApplyFollowCamera 내 직접 대입 블록 선두 배치(온발 경로 보존).");

            // 게이트 ② 탑승 말 루트 유효 — 루트 부재 프레임 대입 스킵(null 내성).
            int rootGate = src.IndexOf("if (mountedHorse != null)", method, System.StringComparison.Ordinal);
            Assert.That(rootGate, Is.GreaterThan(gate).And.LessThan(orbit),
                "게이트 ② 탑승 말 루트 유효 — 접근자 null 프레임은 대입 스킵(NRE 금지).");
            Assert.That(src.IndexOf("HorseMountSystem.MountedHorseRoot", method, System.StringComparison.Ordinal),
                Is.GreaterThan(method).And.LessThan(rootGate),
                "말 루트 취득이 루트 유효 게이트 이전 배치 — 취득→판정→대입 순서 계약.");

            string mountSrc = Read(MountSrcPath);
            Assert.That(mountSrc, Does.Contain("internal static Transform MountedHorseRoot"),
                "말 루트 접근자 정의 — 탑승 개체 단일 진실원에서 산출(상태 이중화 금지).");
            Assert.That(mountSrc, Does.Contain("_mounted = null;"),
                "하차 시 탑승 개체 기록 해제 — 접근자가 자동 null로 수렴(별도 동기 코드 불요 계약).");
        }

        // ── ④ 기록자 충돌 없음 — 에지 팬 비활성 유지 + 접근자 null 안전 ──

        [Test]
        public void Recorder_NoConflict_EdgePanDisabled_AccessorNullSafe()
        {
            string src = Read(MovementSrcPath);
            Assert.That(src, Does.Contain("private const bool CameraEdgePan = false;"),
                "커서 에지 팬 비활성 유지 — yaw 기록자 갱신점 충돌 없음(이중 반응 루프 차단 계약 보존).");

            var prop = typeof(ProjectName.Systems.HorseMountSystem).GetProperty("MountedHorseRoot",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.That(prop, Is.Not.Null, "말 루트 접근자 정적 프로퍼티 존재(리플렉션).");
            Assert.That(prop.PropertyType, Is.EqualTo(typeof(UnityEngine.Transform)), "반환형 Transform 계약.");
            Assert.DoesNotThrow(() => prop.GetValue(null),
                "접근자 getter는 인스턴스/탑승 부재 상태에서도 예외 없이 수렴(부작용 0 — 매 프레임 소비 안전).");
        }
    }
}
